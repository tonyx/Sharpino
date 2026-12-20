namespace Sharpino.Template

open System.Threading
open FsToolkit.ErrorHandling
open Sharpino
open Sharpino.Cache
open FSharpPlus.Operators
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.Storage

open Sharpino.Template.Models
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.MemoryStorage

open FsToolkit.ErrorHandling
open System

type TodoManager(messageSenders: MessageSenders, eventStore: IEventStore<string>, todosViewer: AggregateViewer<TodoAggregate>) =
    new() =
        let memoryStorage = new MemoryStorage()

        let viewer: AggregateViewer<TodoAggregate> =
            fun id -> getAggregateStorageFreshStateViewer<TodoAggregate, TodoEvents, string> memoryStorage id

        TodoManager(NoSender, memoryStorage, viewer)

    member this.AddTodo(todo: Todo) =
        result { return! TodoAggregate todo |> runInit<TodoAggregate, TodoEvents, string> eventStore messageSenders }

    member this.Start(id: TodoId) =
        result {
            return!
                Activate DateTime.Now
                |> runAggregateCommand<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders
        }

    member this.Complete(id: TodoId) =
        result {
            return!
                Complete DateTime.Now
                |> runAggregateCommand<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders
        }

    member this.GetTodo(id: TodoId) =
        result {
            let! _, TodoAggregate result = todosViewer id.Value
            return result
        }

    member this.GetTodosAsync(?ct: CancellationToken) =
        taskResult {
            let ct = defaultArg ct CancellationToken.None

            let! todos =
                StateView.getAggregateStatesInATimeIntervalAsync<TodoAggregate, TodoEvents, string>
                    eventStore
                    DateTime.MinValue
                    DateTime.MaxValue
                    (ct |> Some)

            return todos |> List.map (fun (_, TodoAggregate t) -> t)
        }

    member this.UpdatePrivateData (id: TodoId) (privateData: string) =
        result {
            return!
                UpdatePrivateData privateData
                |> runAggregateCommand<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders
        }

    member this.GetSensibleEventsAsync(id: TodoId) =
        taskResult {
            let! events =
                StateView.getFilteredAggregateEventsInATimeIntervalAsync<TodoAggregate, TodoEvents, string>
                    id.Value
                    eventStore
                    DateTime.MinValue
                    DateTime.MaxValue
                    (fun (ev: TodoEvents) -> ev.IsPrivateDataUpdated)
                    None

            return events
        }

    member this.ReplaceSensibleDataEvents (id: TodoId) (dummyData: string) =
        taskResult {
            let replacement = TodoEvents.PrivateDataUpdated dummyData
            let serializedUpdatePrivateData = replacement.Serialize
            let replacementPredicate = fun (x: TodoEvents) -> x.IsPrivateDataUpdated

            let composedReplacementPredicate =
                fun (event: string) ->
                    result {
                        let! deserialized = TodoEvents.Deserialize event
                        return replacementPredicate deserialized
                    }

            let! replaceSensibleData =
                eventStore.GDPRReplaceEventsByPredicate
                    TodoAggregate.Version
                    TodoAggregate.StorageName
                    id.Value
                    composedReplacementPredicate
                    serializedUpdatePrivateData

            return ()
        }

    member this.ReplaceSensibleDataEventsAsync (id: TodoId) (dummyData: string) =
        taskResult {
            let replacement = TodoEvents.PrivateDataUpdated dummyData
            let serializedUpdatePrivateData = replacement.Serialize
            let replacementPredicate = fun (x: TodoEvents) -> x.IsPrivateDataUpdated

            let composedReplacementPredicate =
                fun (event: string) ->
                    result {
                        let! deserialized = TodoEvents.Deserialize event
                        return replacementPredicate deserialized
                    }

            let! replaceSensibleData =
                eventStore.GDPRReplaceEventsByPredicateAsync(
                    TodoAggregate.Version,
                    TodoAggregate.StorageName,
                    id.Value,
                    composedReplacementPredicate,
                    serializedUpdatePrivateData
                )

            return ()
        }
