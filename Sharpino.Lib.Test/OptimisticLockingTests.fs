module Sharpino.Lib.Test.OptimisticLockingTests

open System
open System.Reflection
open System.Threading
open System.Threading.Tasks
open Expecto
open Sharpino
open Sharpino.Core
open Sharpino.Cache
open Sharpino.Storage
open Sharpino.CommandHandler
open Sharpino.EventBroker
open Sharpino.MemoryStorage
open Sharpino.MailBoxProcessors
open Sharpino.Lib.Test.Models.SampleObject.SampleObject
open Sharpino.Lib.Test.Models.SampleObject.Events
open Sharpino.Lib.Test.Models.SampleObject.Commands

type OptimisticLockInjectingProxy<'F>() =
    inherit DispatchProxy()
    let mutable inner : IEventStore<'F> = Unchecked.defaultof<_>
    let mutable remainingFailures = 0
    let mutable writeAttempts = 0

    member _.Configure(store: IEventStore<'F>, failuresToInject: int) =
        inner <- store
        remainingFailures <- failuresToInject
        writeAttempts <- 0

    member _.WriteAttempts = writeAttempts

    override _.Invoke(targetMethod: MethodInfo, args: obj[]) : obj =
        if not (isNull targetMethod) &&
           (targetMethod.Name = "AddAggregateEventsMdAsync" || targetMethod.Name = "MultiAddAggregateEventsMdAsync") then
            let attempt = Interlocked.Increment(&writeAttempts)
            let shouldFail =
                let prev = Interlocked.Decrement(&remainingFailures)
                prev >= 0
            if shouldFail then
                let errRes : Result<List<int>, string> =
                    Error "P0001: Optimistic locking check failed: expected last event id 1, but found 2"
                let errMultiRes : Result<List<List<int>>, string> =
                    Error "P0001: Optimistic locking check failed: expected last event id 1, but found 2"
                if targetMethod.Name = "AddAggregateEventsMdAsync" then
                    Task.FromResult(errRes) :> obj
                else
                    Task.FromResult(errMultiRes) :> obj
            else
                targetMethod.Invoke(inner, args)
        else
            targetMethod.Invoke(inner, args)

let createFaultInjectingStore (inner: IEventStore<string>) (failuresToInject: int) =
    let proxy = DispatchProxy.Create<IEventStore<string>, OptimisticLockInjectingProxy<string>>()
    let typedProxy = proxy :?> OptimisticLockInjectingProxy<string>
    typedProxy.Configure(inner, failuresToInject)
    proxy, typedProxy

[<Tests>]
let tests =
    testSequenced <| testList "Optimistic Locking, Cache Eviction, and Multi-Processor Coordination Tests" [

        testCaseAsync "postToMultipleProcessorsAsync with opposite ID orderings is deadlock-free and non-overlapping" <| async {
            let idA = Guid.NewGuid()
            let idB = Guid.NewGuid()
            let mutable activeCount = 0
            let mutable overlapDetected = false

            let work (targets: (string * Guid) list) =
                postToMultipleProcessorsAsync targets (fun () ->
                    task {
                        let current = Interlocked.Increment(&activeCount)
                        if current > 1 then
                            overlapDetected <- true
                        do! Task.Delay(20)
                        Interlocked.Decrement(&activeCount) |> ignore
                        return Ok ()
                    })

            let tasks =
                [ for i in 1 .. 10 do
                    if i % 2 = 0 then
                        yield work [ ("_testStreamA", idA); ("_testStreamB", idB) ]
                    else
                        yield work [ ("_testStreamB", idB); ("_testStreamA", idA) ] ]

            let! results = Task.WhenAll(tasks) |> Async.AwaitTask
            for r in results do
                Expect.isOk r "Every coordinated task should succeed"
            Expect.isFalse overlapDetected "Coordinated multi-processor sections must never overlap"
        }

        testCaseAsync "postToMultipleProcessorsAsync deduplicates repeated targets without self-deadlock" <| async {
            let idA = Guid.NewGuid()
            let! res =
                postToMultipleProcessorsAsync
                    [ ("_testStreamA", idA); ("_testStreamA", idA); ("_testStreamA", idA) ]
                    (fun () -> task { return Ok () })
                |> Async.AwaitTask
            Expect.isOk res "Duplicate targets must not self-deadlock"
        }

        testCaseAsync "concurrent single-aggregate and multi-aggregate commands serialize cleanly" <| async {
            AggregateCache3.Instance.Clear()
            let memStore = MemoryStorage() :> IEventStore<string>
            let idA = Guid.NewGuid()
            let idB = Guid.NewGuid()

            Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(idA, "InitA"))) "Init A"
            Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(idB, "InitB"))) "Init B"

            let singleTask =
                runAggregateCommandMdAsync<SampleObject, SampleObjectEvents, string>
                    idA memStore MessageSenders.NoSender Metadata.Empty (RenameSampleObject "SingleA") None
            let multiTask =
                runNAggregateCommandsMdAsync<SampleObject, SampleObjectEvents, string>
                    [ idA; idB ] memStore MessageSenders.NoSender Metadata.Empty
                    [ RenameSampleObject "MultiA"; RenameSampleObject "MultiB" ] None

            let! results = Task.WhenAll([| singleTask; multiTask |]) |> Async.AwaitTask
            Expect.isOk results.[0] "Single-aggregate command should succeed"
            Expect.isOk results.[1] "Multi-aggregate command should succeed"
        }

        testCaseAsync "runAggregateCommandMdAsync evicts AggregateCache3 on P0001 when retry is disabled (0)" <| async {
            let prevRetries = optimisticLockMaxRetries
            try
                optimisticLockMaxRetries <- 0
                AggregateCache3.Instance.Clear()
                let memStore = MemoryStorage() :> IEventStore<string>
                let sampleId = Guid.NewGuid()
                Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(sampleId, "Initial"))) "Init should succeed"

                // Ensure cache is populated before failure
                Expect.isSome (AggregateCache3.Instance.GetEntry sampleId) "Cache must be populated after runInit"

                let (faultyStore, proxy) = createFaultInjectingStore memStore 1
                let cmd = RenameSampleObject "ShouldFail" :> AggregateCommand<SampleObject, SampleObjectEvents>
                let! res =
                    runAggregateCommandMdAsync<SampleObject, SampleObjectEvents, string>
                        sampleId faultyStore MessageSenders.NoSender Metadata.Empty cmd None
                    |> Async.AwaitTask

                Expect.isError res "Command should fail when retry is 0"
                Expect.equal proxy.WriteAttempts 1 "Should only attempt write once when retry is 0"
                Expect.isNone (AggregateCache3.Instance.GetEntry sampleId) "AggregateCache3 must be evicted on P0001 failure"
            finally
                optimisticLockMaxRetries <- prevRetries
        }

        testCaseAsync "runAggregateCommandMdAsync evicts cache, reloads, and succeeds on retry once (1)" <| async {
            let prevRetries = optimisticLockMaxRetries
            try
                optimisticLockMaxRetries <- 1
                AggregateCache3.Instance.Clear()
                let memStore = MemoryStorage() :> IEventStore<string>
                let sampleId = Guid.NewGuid()
                Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(sampleId, "Initial"))) "Init should succeed"

                let (faultyStore, proxy) = createFaultInjectingStore memStore 1
                let cmd = RenameSampleObject "RecoveredName" :> AggregateCommand<SampleObject, SampleObjectEvents>
                let! res =
                    runAggregateCommandMdAsync<SampleObject, SampleObjectEvents, string>
                        sampleId faultyStore MessageSenders.NoSender Metadata.Empty cmd None
                    |> Async.AwaitTask

                Expect.isOk res "Command should succeed on retry after P0001 eviction"
                Expect.equal proxy.WriteAttempts 2 "Should attempt write twice (1 failure + 1 retry)"
                let cachedState = AggregateCache3.Instance.GetState sampleId |> Result.get :?> SampleObject
                Expect.equal cachedState.Name "RecoveredName" "Cached state should reflect retried command"
            finally
                optimisticLockMaxRetries <- prevRetries
        }

        testCaseAsync "runNAggregateCommandsMdAsync evicts all involved aggregates and succeeds on retry once (1)" <| async {
            let prevRetries = optimisticLockMaxRetries
            try
                optimisticLockMaxRetries <- 1
                AggregateCache3.Instance.Clear()
                let memStore = MemoryStorage() :> IEventStore<string>
                let id1 = Guid.NewGuid()
                let id2 = Guid.NewGuid()
                Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(id1, "Init1"))) "Init 1"
                Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(id2, "Init2"))) "Init 2"

                let (faultyStore, proxy) = createFaultInjectingStore memStore 1
                let! res =
                    runNAggregateCommandsMdAsync<SampleObject, SampleObjectEvents, string>
                        [ id1; id2 ] faultyStore MessageSenders.NoSender Metadata.Empty
                        [ RenameSampleObject "Updated1"; RenameSampleObject "Updated2" ] None
                    |> Async.AwaitTask

                Expect.isOk res "Multi-aggregate command should succeed on retry after P0001 eviction"
                Expect.equal proxy.WriteAttempts 2 "Should attempt multi-write twice"
                Expect.equal ((AggregateCache3.Instance.GetState id1 |> Result.get :?> SampleObject).Name) "Updated1" "Aggregate 1 updated"
                Expect.equal ((AggregateCache3.Instance.GetState id2 |> Result.get :?> SampleObject).Name) "Updated2" "Aggregate 2 updated"
            finally
                optimisticLockMaxRetries <- prevRetries
        }

        testCaseAsync "domain error from command.Execute does not evict cache or retry" <| async {
            let prevRetries = optimisticLockMaxRetries
            try
                optimisticLockMaxRetries <- 1
                AggregateCache3.Instance.Clear()
                let memStore = MemoryStorage() :> IEventStore<string>
                let sampleId = Guid.NewGuid()
                Expect.isOk (runInit<SampleObject, SampleObjectEvents, string> memStore MessageSenders.NoSender (SampleObject.MkSampleObject(sampleId, "SameName"))) "Init"

                let (faultyStore, proxy) = createFaultInjectingStore memStore 0
                let cmd = RenameSampleObject "SameName" :> AggregateCommand<SampleObject, SampleObjectEvents>
                let! res =
                    runAggregateCommandMdAsync<SampleObject, SampleObjectEvents, string>
                        sampleId faultyStore MessageSenders.NoSender Metadata.Empty cmd None
                    |> Async.AwaitTask

                Expect.isError res "Domain validation error should fail"
                Expect.equal proxy.WriteAttempts 0 "Domain error must not reach event store or retry"
                Expect.isSome (AggregateCache3.Instance.GetEntry sampleId) "Domain error must not evict AggregateCache3"
            finally
                optimisticLockMaxRetries <- prevRetries
        }
    ]
