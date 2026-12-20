module Tests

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
open Sharpino.Sanitizer
open Sharpino.Storage

Env.Load() |> ignore
let connection =
    Environment.GetEnvironmentVariable("CONNECTION_STRING")
    
let pgEventStore:IEventStore<byte[]> = PgBinaryStore.PgBinaryStore connection

let setUp () =
    pgEventStore.Reset StudentAggregate.Version StudentAggregate.StorageName
    pgEventStore.ResetAggregateStream StudentAggregate.Version StudentAggregate.StorageName
    pgEventStore.Reset CourseAggregate.Version CourseAggregate.StorageName
    pgEventStore.ResetAggregateStream CourseAggregate.Version CourseAggregate.StorageName
    AggregateCache3.Instance.Clear()

let courseViewer = getAggregateStorageFreshStateViewer<CourseAggregate, CourseEvents, byte[]> pgEventStore
let studentViewer = getAggregateStorageFreshStateViewer<StudentAggregate, StudentEvents, byte[]> pgEventStore

let courseViewerAsync = 
    fun (id: Guid) -> getAggregateStorageFreshStateViewerAsync<CourseAggregate, CourseEvents, byte[]> pgEventStore None id |> Async.AwaitTask |> Async.RunSynchronously
let studentViewerAsync = 
    fun (id: Guid) -> getAggregateStorageFreshStateViewerAsync<StudentAggregate, StudentEvents, byte[]> pgEventStore None id |> Async.AwaitTask |> Async.RunSynchronously

let courseManager = CourseManager(pgEventStore, courseViewer, studentViewer, MessageSenders.NoSender)
let courseManagerAsync = CourseManager(pgEventStore, courseViewerAsync, studentViewerAsync, MessageSenders.NoSender)


[<Tests>]
let tests =
    testList "samples" 
        [
            testCase "add a course and a student" <| fun _ ->
                setUp ()
                let course = Course.MkCourse ("math", 10)
                let student = Student.MkStudent ("Jack", 3)
                let courseCreated = courseManager.AddCourse course
                let studentCreated = courseManager.AddStudent student
                Expect.isTrue courseCreated.IsOk "Course not created"
                Expect.isTrue studentCreated.IsOk "student not created"
                let courseRetrieved = courseManager.GetCourse course.Id
                let studentRetrieved = courseManager.GetStudent student.Id

                Expect.isOk courseRetrieved "Course not retrieved"
                Expect.isOk studentRetrieved "Student not retrieved"

            testCase "Sanitization How-To: Student stream with corrupted event is healed via StudentNoOp" <| fun _ ->
                setUp ()
                let student = Student.MkStudent ("SanitizedStudent", 4)
                let studentCreated = courseManager.AddStudent student
                Expect.isTrue studentCreated.IsOk "student created"

                let lastEventId = pgEventStore.TryGetLastAggregateEventId StudentAggregate.Version StudentAggregate.StorageName student.Id |> Option.defaultValue 0

                // Inject corrupt event into student aggregate stream (invalid binary bytes)
                let corruptBytes: byte[] = [| 0uy; 1uy; 2uy; 3uy; 4uy |]
                let insertRes =
                    pgEventStore.AddAggregateEventsMd
                        lastEventId StudentAggregate.Version StudentAggregate.StorageName student.Id "corrupt test" [corruptBytes]
                Expect.isOk insertRes "Corrupt event inserted"

                // Unforgiving evolve fails
                AggregateCache3.Instance.Clear()
                let studentStateRes = courseManager.GetStudent student.Id
                Expect.isError studentStateRes "Unforgiving evolve should fail on corrupt event"

                // Run aggregate sanitization using StudentNoOp
                let sanitizeRes =
                    Sharpino.Sanitizer.sanitizeAggregateStream<StudentAggregate, StudentEvents, byte[]>
                        pgEventStore
                        student.Id
                        StudentEvents.StudentNoOp
                        None

                Expect.isOk sanitizeRes "Sanitization should succeed"
                let report = sanitizeRes |> Result.get
                Expect.isFalse report.IsClean "Stream was repaired"
                Expect.equal report.Actions.Length 1 "Exactly 1 corrupted event was patched to StudentNoOp"

                // Clear cache and retrieve again -> now succeeds
                AggregateCache3.Instance.Clear()
                let cleanStudentRes = courseManager.GetStudent student.Id
                Expect.isOk cleanStudentRes "Should successfully rebuild aggregate after sanitization"
                Expect.equal cleanStudentRes.OkValue.Name "SanitizedStudent" "Student name matches"
                
            testCase "insert 1000 students" <| fun _ ->
                setUp ()
                let students = Array.init 1000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                Array.iter (fun student -> courseManager.AddStudent student |> ignore) students
                stopwatch.Stop()
                printfn "Inserting 1000 students took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 5000 students" <| fun _ ->
                setUp ()
                let students = Array.init 5000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                Array.iter (fun student -> courseManager.AddStudent student |> ignore) students
                stopwatch.Stop()
                printfn "Inserting 5000 students took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 10000 students" <| fun _ ->
                setUp ()
                let students = Array.init 10000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                Array.iter (fun student -> courseManager.AddStudent student |> ignore) students
                stopwatch.Stop()
                printfn "Inserting 10000 students took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 1000 students in batch" <| fun _ ->
                setUp ()
                let students =
                    Array.init 1000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManager.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 1000 students in batch took %d ms" stopwatch.ElapsedMilliseconds
            
            testCase "insert 5000 students in batch" <| fun _ ->
                setUp ()
                let students =
                    Array.init 5000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManager.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 5000 students in batch took %d ms" stopwatch.ElapsedMilliseconds
            
            testCase "insert 10000 students in batch" <| fun _ ->
                setUp ()
                let students =
                    Array.init 10000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManager.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 10000 students in batch took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 100000 students in batch" <| fun _ ->
                setUp ()
                let students =
                    Array.init 100000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManager.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 10000 students in batch took %d ms" stopwatch.ElapsedMilliseconds   

            testCase "add a student only async" <| fun _ ->
                setUp ()
                let student = Student.MkStudent ("Jack", 3)
                let studentCreated = courseManagerAsync.AddStudent student
                Expect.isTrue studentCreated.IsOk "student not created"
                let studentRetrieved = courseManagerAsync.GetStudent student.Id
                Expect.isOk studentRetrieved "Student not retrieved"

            testCase "add a student async, retrieve snapshot " <| fun _ ->
                setUp ()
                let student = Student.MkStudent ("Jack", 3)
                let studentCreated = courseManagerAsync.AddStudent student
                Expect.isTrue studentCreated.IsOk "student not created"
                let snapshot = pgEventStore.TryGetLastAggregateSnapshot StudentAggregate.Version StudentAggregate.StorageName student.Id
                Expect.isTrue snapshot.IsOk "snapshot not found"
                let (_, snap) = snapshot.OkValue
                let student = StudentAggregate.Deserialize snap
                Expect.isOk student "student not deserialized"

            testCase "add a studen, retrieve snapshot " <| fun _ ->
                setUp ()
                let student = Student.MkStudent ("Jack", 3)
                let studentCreated = courseManager.AddStudent student
                Expect.isTrue studentCreated.IsOk "student not created"
                let snapshot = pgEventStore.TryGetLastAggregateSnapshot StudentAggregate.Version StudentAggregate.StorageName student.Id
                Expect.isTrue snapshot.IsOk "snapshot not found"
                let (_, snap) = snapshot.OkValue
                let student = StudentAggregate.Deserialize snap
                Expect.isOk student "student not deserialized"

            testCase "serialize and deserialize a student" <| fun _ ->
                let student = Student.MkStudent ("Jack", 3)
                let serialized = (StudentAggregate student).Serialize
                let deserialized = StudentAggregate.Deserialize serialized
                Expect.isOk deserialized "student not deserialized"
                let (StudentAggregate student') = deserialized.OkValue
                Expect.equal student student' "must be equal"

            testCase "create a snapshot of student, retrieve it and deserialize it " <| fun _ ->
                setUp ()
                let student = Student.MkStudent ("Jack", 3)
                let serialized = (StudentAggregate student).Serialize
                let stored = pgEventStore.SetInitialAggregateState student.Id StudentAggregate.Version StudentAggregate.StorageName serialized
                Expect.isOk stored "should store the initial state"
                let snapshot = pgEventStore.TryGetLastAggregateSnapshot StudentAggregate.Version StudentAggregate.StorageName student.Id
                Expect.isOk snapshot "snapshot not found"
                let (_, snap) = snapshot.OkValue
                Expect.equal snap serialized "snapshot not equal to serialized"

            testCase "add a course and a student async" <| fun _ ->
                setUp ()
                let course = Course.MkCourse ("math", 10)
                let student = Student.MkStudent ("Jack", 3)
                let courseCreated = courseManagerAsync.AddCourse course
                let studentCreated = courseManagerAsync.AddStudent student
                Expect.isTrue courseCreated.IsOk "Course not created"
                Expect.isTrue studentCreated.IsOk "student not created"
                let courseRetrieved = courseManagerAsync.GetCourse course.Id
                let studentRetrieved = courseManagerAsync.GetStudent student.Id
                Expect.isOk courseRetrieved "Course not retrieved"
                Expect.isOk studentRetrieved "Student not retrieved"
                
            testCase "insert 1000 students async" <| fun _ ->
                setUp ()
                let students = Array.init 1000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                Array.iter (fun student -> courseManagerAsync.AddStudent student |> ignore) students
                stopwatch.Stop()
                printfn "Inserting 1000 students took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 5000 students async" <| fun _ ->
                setUp ()
                let students = Array.init 5000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                Array.iter (fun student -> courseManagerAsync.AddStudent student |> ignore) students
                stopwatch.Stop()
                printfn "Inserting 5000 students took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 10000 students async" <| fun _ ->
                setUp ()
                let students = Array.init 10000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                Array.iter (fun student -> courseManagerAsync.AddStudent student |> ignore) students
                stopwatch.Stop()
                printfn "Inserting 10000 students took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 1000 students in batch async" <| fun _ ->
                setUp ()
                let students =
                    Array.init 1000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManagerAsync.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 1000 students in batch took %d ms" stopwatch.ElapsedMilliseconds
            
            testCase "insert 5000 students in batch async" <| fun _ ->
                setUp ()
                let students =
                    Array.init 5000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManagerAsync.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 5000 students in batch took %d ms" stopwatch.ElapsedMilliseconds
            
            testCase "insert 10000 students in batch async" <| fun _ ->
                setUp ()
                let students =
                    Array.init 10000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManagerAsync.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 10000 students in batch took %d ms" stopwatch.ElapsedMilliseconds
                
            testCase "insert 100000 students in batch async" <| fun _ ->
                setUp ()
                let students =
                    Array.init 100000 (fun _ -> Student.MkStudent (Guid.NewGuid().ToString(), 3))
                let stopwatch = Stopwatch()
                stopwatch.Start()
                courseManagerAsync.AddMultipleStudents students |> ignore
                stopwatch.Stop()
                printfn "Inserting 10000 students in batch took %d ms" stopwatch.ElapsedMilliseconds   

            testCase "filtered students retrieval" <| fun _ ->
                setUp ()
                let students = [|
                    Student.MkStudent ("Jack", 3)
                    Student.MkStudent ("John", 5)
                    Student.MkStudent ("James", 3)
                |]
                courseManagerAsync.AddMultipleStudents students |> ignore
                let filtered = courseManagerAsync.GetStudentsFilteredAsync (fun s -> s.MaxNumberOfCourses = 5) |> Async.AwaitTask |> Async.RunSynchronously
                Expect.isOk filtered "Filtered results should be ok"
                let result = filtered.OkValue
                Expect.equal result.Length 1 "Should find only one student"
                Expect.equal (result.[0] |> snd).Name "John" "Should be John"
        ]
        |> testSequenced
    
    
    
