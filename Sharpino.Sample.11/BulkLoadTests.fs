module BulkLoadTests

open System
open System.Diagnostics
open Expecto
open Sharpino
open Sharpino.Cache
open Sharpino.CommandHandler
open Sharpino.EventBroker
open Sharpino.Sample._11.Course
open Sharpino.Sample._11.CourseEvents
open Sharpino.Sample._11.CourseManager

open DotNetEnv
open Sharpino.Sample._11.Student
open Sharpino.Sample._11.StudentEvents
open Sharpino.Sample._11.Infrastructure
open Sharpino.Storage


Env.Load() |> ignore
let password = Environment.GetEnvironmentVariable("password")
let connection =
    "Server=127.0.0.1;"+
    "Database=sharpino_item;" +
    "User Id=safe;"+
    $"Password={password}"
    
let pgEventStore:IEventStore<string> = PgStorage.PgEventStore connection

let setUp () =
    pgEventStore.Reset StudentAggregate.Version StudentAggregate.StorageName
    pgEventStore.ResetAggregateStream StudentAggregate.Version StudentAggregate.StorageName
    pgEventStore.Reset CourseAggregate.Version CourseAggregate.StorageName
    pgEventStore.ResetAggregateStream CourseAggregate.Version CourseAggregate.StorageName
    AggregateCache3.Instance.Clear()


let courseViewer = getAggregateStorageFreshStateViewer<CourseAggregate, CourseEvents, string> pgEventStore
let studentViewer = getAggregateStorageFreshStateViewer<StudentAggregate, StudentEvents, string> pgEventStore

let courseManager =
    CourseManager(
        pgEventStore,
        courseViewer,
        studentViewer,
        MessageSenders.NoSender,
            fun () ->
                StateView.getAllAggregateStates<StudentAggregate, StudentEvents, string>
                   pgEventStore
        )
[<Tests>]
let tests =
    // ignore those tests at the moment (equivalent experiment is in Tests.fs) 
    ptestList "bulk load examples" [
       testCase "add many courses, retrieve them all as a bulk operation" <| fun _ ->
           setUp ()
           let courses =
               [ for i in 1 .. 100 -> Course.MkCourse ("course" + i.ToString(), 10) ]
               |> Array.ofList
           let added = courseManager.AddMultipleCourses courses
           Expect.isOk added "should be ok"
           let coursesIds = courses |> Array.map (fun c -> c.CourseId)
           let retrieved = courseManager.GetCourses coursesIds
           Expect.isOk retrieved "should be ok"
           let retrievedCourses = retrieved.OkValue |> List.map (fun (x: Course) -> x.CourseId)
           Expect.equal (coursesIds |> Set.ofArray) (retrievedCourses |> Set.ofList) "should be equal"
           
       testCase "add a course and then get by getCourse" <| fun _ ->
           let course = Course.MkCourse ("course", 10)
           let added = courseManager.AddCourse course
           let removeCache = AggregateCache3.Instance.Clear ()
           let retrieved = courseManager.GetCourse course.CourseId
           Expect.isOk retrieved "should be ok"
           let retrievedCourse = retrieved.OkValue
           Expect.equal course retrievedCourse "should be equal"
      
       // see later 
       testCase "add a course and then get by getLastAggregateSnapshotOrStateCache - Ok" <| fun _ ->
           let course = Course.MkCourse ("course", 10)
           let added = courseManager.AddCourse course
           let removeCache = AggregateCache3.Instance.Clear ()
           let retrieved = Sharpino.StateView.getLastAggregateSnapshot<CourseAggregate, string> course.CourseId.Id CourseAggregate.Version CourseAggregate.StorageName pgEventStore
           Expect.isOk retrieved "should be ok"
           let retrievedOkValue = retrieved.OkValue
           Expect.isSome retrievedOkValue "should be some"
           let retrievedOkValueValue = retrievedOkValue.Value
           let retrievedOkValueValueId = retrievedOkValueValue |> fst
           let (_, CourseAggregate retrievedOkValueValueState) = retrievedOkValueValue
           Expect.equal course.CourseId retrievedOkValueValueState.CourseId "should be equal"
           
    ]
    |> testSequenced
           
