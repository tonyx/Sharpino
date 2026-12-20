module Tests

open System
open System.Linq
open Expecto
open DotNetEnv
open Sharpino
open Sharpino.Cache
open Sharpino.CommandHandler
open Sharpino.Storage
open Sharpino.Sample._15.Course
open Sharpino.Sample._15.CourseEvents
open Sharpino.Sample._15.Student
open Sharpino.Sample._15.StudentEvents
open Sharpino.Sample._15.Enrollment
open Sharpino.Sample._15.EnrollmentEvents
open Sharpino.Sample._15.CourseManager
open Sharpino.Sample._15.Infrastructure
open Sharpino.EventBroker
open Sharpino.Core
open Sharpino.Sanitizer
open Sharpino.Sample._15.Commons.Definitions
open FsToolkit.ErrorHandling

// Load environment variables from .env file
Env.Load() |> ignore
let connection = Environment.GetEnvironmentVariable("CONNECTION_STRING")
let pgEventStore: IEventStore<string> = PgStorage.PgEventStore connection

let setUp () =
    pgEventStore.Reset StudentAggregate.Version StudentAggregate.StorageName |> ignore
    pgEventStore.ResetAggregateStream StudentAggregate.Version StudentAggregate.StorageName |> ignore
    pgEventStore.Reset CourseAggregate.Version CourseAggregate.StorageName |> ignore
    pgEventStore.ResetAggregateStream CourseAggregate.Version CourseAggregate.StorageName |> ignore
    pgEventStore.Reset EnrollmentsAggregate.Version EnrollmentsAggregate.StorageName |> ignore
    pgEventStore.ResetAggregateStream EnrollmentsAggregate.Version EnrollmentsAggregate.StorageName |> ignore
    AggregateCache3.Instance.Clear()
    DetailsCache.Instance.Clear()

let courseViewer = getAggregateStorageFreshStateViewer<CourseAggregate, CourseEvents, string> pgEventStore
let studentViewer = getAggregateStorageFreshStateViewer<StudentAggregate, StudentEvents, string> pgEventStore
let enrollmentViewer = getAggregateStorageFreshStateViewer<EnrollmentsAggregate, EnrollmentEvents, string> pgEventStore

let courseManager = 
    CourseManager(
        pgEventStore, 
        MessageSenders.NoSender,
        courseViewer,
        studentViewer,
        enrollmentViewer
    )

[<Tests>]
let tests =
    testList "samples" [
        testCase "add a course and a student" <| fun _ ->
            setUp ()
            let course = Course.MkCourse "math" 10
            let student = Student.MkStudent "Jack" 3
            let courseCreated = courseManager.AddCourse course
            let studentCreated = courseManager.AddStudent student
            Expect.isTrue courseCreated.IsOk "Course not created"
            Expect.isTrue studentCreated.IsOk "student not created"

        testCaseAsync "enroll a student to a course twice should fail" <| async {
            setUp()
            let course = Course.MkCourse "Math" 10
            let student = Student.MkStudent "John" 3
            let courseCreated = courseManager.AddCourse course
            let studentCreated = courseManager.AddStudent student

            Expect.isOk courseCreated "Course creation failed"
            Expect.isOk studentCreated "Student creation failed"

            let firstEnrollment = courseManager.CreateEnrollment student.StudentId course.CourseId
            Expect.isOk firstEnrollment "First enrollment failed"

            let secondEnrollment = courseManager.CreateEnrollment student.StudentId course.CourseId
            Expect.isError secondEnrollment "Second enrollment should have failed"
        }

        testCaseAsync "get non-refreshable student details" <| async {
            setUp()
            let course1 = Course.MkCourse "Math" 10
            let course2 = Course.MkCourse "Science" 10
            let student = Student.MkStudent "John" 3
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddCourse course2
            let _ = courseManager.AddStudent student

            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId

            let details = courseManager.GetEphemeralDetails student.StudentId
            Expect.isOk details "Could not get student details"

            let studentDetails = details.OkValue
            Expect.equal studentDetails.Student student "Student should be the same"
            Expect.hasLength studentDetails.EnrolledInCourses 2 "Expected two courses"
            Expect.contains studentDetails.EnrolledInCourses course1 "Student should be enrolled in Math"
            Expect.contains studentDetails.EnrolledInCourses course2 "Student should be enrolled in Science"
        }
        
        testCase "get student details" <| fun _ -> 
            setUp()
            let course1 = Course.MkCourse "Math" 10
            let course2 = Course.MkCourse "Science" 10
            let student = Student.MkStudent "John" 3
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddCourse course2
            let _ = courseManager.AddStudent student

            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId

            let details = courseManager.GetDetails student.StudentId
            Expect.isOk details "Could not get student details"

            let studentDetails = details.OkValue
            Expect.equal studentDetails.Student student "Student should be the same"
            Expect.hasLength studentDetails.EnrolledInCourses 2 "Expected two courses"
            Expect.contains studentDetails.EnrolledInCourses course1 "Student should be enrolled in Math"
            Expect.contains studentDetails.EnrolledInCourses course2 "Student should be enrolled in Science"
        
        testCase "enroll a student in a course then get the studentDetails, then rename the course
                then get the student detail again and the course results renamed" <| fun _ ->
            setUp ()
            let course1 = Course.MkCourse "Math" 10
            let student = Student.MkStudent "Science" 10
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddStudent student
            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let details = courseManager.GetDetails student.StudentId
            let _ = courseManager.RenameCourse course1.CourseId "Mathematics"
            let details2 = courseManager.GetDetails student.StudentId
            Expect.isOk details "Could not get student details"
            Expect.isOk details2 "Could not get student details"
            
        testCase "enroll a student in a course and then get the studentDetails,
            then enroll the student in another course and get the studentDetails again" <| fun _ ->
            setUp ()
            let course1 = Course.MkCourse "Math" 10
            let course2 = Course.MkCourse "English" 10
            let student  = Student.MkStudent "John" 10
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddCourse course2
            let _ = courseManager.AddStudent student
            
            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let details = courseManager.GetDetails student.StudentId
            let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId
            let details2 = courseManager.GetDetails student.StudentId
            Expect.equal details.OkValue.EnrolledInCourses.Length 1 "Expected one course"
            Expect.equal details2.OkValue.EnrolledInCourses.Length 2 "Expected two courses"
        
        testCase "enroll a student in a course and then get the studentDetails
                then enroll the student in another course and rename that course and get the student
                details again. Verify that the course name is updated" <| fun _ ->
            setUp ()
            let course1 = Course.MkCourse "English" 10
            let course2 = Course.MkCourse "Math" 10
            let student = Student.MkStudent "John" 10
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddCourse course2
            let _ = courseManager.AddStudent student
            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let details = courseManager.GetDetails student.StudentId
            Expect.isOk details "Could not get student details"
            let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId
            let _ = courseManager.RenameCourse course2.CourseId "Mathematics"
            let details2 = courseManager.GetDetails student.StudentId

            Expect.equal details.OkValue.EnrolledInCourses.Length 1 "Expected one course"
            Expect.equal details2.OkValue.EnrolledInCourses.Length 2 "Expected two courses"
            Expect.equal (details2.OkValue.EnrolledInCourses |> Array.tryFind (fun c -> c.CourseId = course2.CourseId)).Value.Name "Mathematics" "Expected course name to be updated"

        testCaseAsync "get courses for a student" <| async {
            setUp()
            let course1 = Course.MkCourse "Math" 10
            let course2 = Course.MkCourse "Science" 10
            let student = Student.MkStudent "John" 3
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddCourse course2
            let _ = courseManager.AddStudent student

            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId

            let courses = courseManager.GetCourses student.StudentId
            Expect.isOk courses "Could not get courses for student"

            let coursesList = courses.OkValue
            Expect.hasLength coursesList 2 "Expected two courses"
            Expect.contains coursesList course1 "Student should be enrolled in Math"
            Expect.contains coursesList course2 "Student should be enrolled in Science"
        }
        
        testCaseTask "get courses for a student, async version" <| fun _ ->
            task {
                setUp()
                let course1 = Course.MkCourse "Math" 10
                let course2 = Course.MkCourse "Science" 10
                let student = Student.MkStudent "John" 3
                let! addCourse1 =
                    courseManager.AddCourseAsync course1
                Expect.isOk addCourse1 "Could not add course"
                let! addCourse2 =
                    courseManager.AddCourseAsync course2
                Expect.isOk addCourse2 "Could not add course"
                let! addStudent =
                    courseManager.AddStudentAsync student
                Expect.isOk addStudent "Could not add student"

                let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
                let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId

                let courses = courseManager.GetCourses student.StudentId
                Expect.isOk courses "Could not get courses for student"

                let coursesList = courses.OkValue
                Expect.hasLength coursesList 2 "Expected two courses"
                Expect.contains coursesList course1 "Student should be enrolled in Math"
                Expect.contains coursesList course2 "Student should be enrolled in Science"
            }
        
        testCaseTask "get courses for a student, async version 2" <| fun _ -> 
            task {
                setUp()
                let course1 = Course.MkCourse "Math" 10
                let course2 = Course.MkCourse "Science" 10
                let student = Student.MkStudent "John" 3
                let! _ = courseManager.AddCourseAsync course1
                let! _ = courseManager.AddCourseAsync course2
                let! _ = courseManager.AddStudentAsync student

                let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
                let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId

                let courses = courseManager.GetCourses student.StudentId
                Expect.isOk courses "Could not get courses for student"

                let coursesList = courses.OkValue
                Expect.hasLength coursesList 2 "Expected two courses"
                Expect.contains coursesList course1 "Student should be enrolled in Math"
                Expect.contains coursesList course2 "Student should be enrolled in Science"
            }
        
        testCaseTask "get courses for a student, async version 3" <| fun _ -> 
            task {
                setUp()
                let course1 = Course.MkCourse "Math" 10
                let course2 = Course.MkCourse "Science" 10
                let student = Student.MkStudent "John" 3
                let! addCourses = courseManager.AddCoursesAsync [|course1; course2|]
                Expect.isOk addCourses "Could not add courses"
                let! addStudent = courseManager.AddStudentAsync student
                Expect.isOk addStudent "Could not add student"

                let createFirstEnrollment = courseManager.CreateEnrollment student.StudentId course1.CourseId
                Expect.isOk createFirstEnrollment "Could not create first enrollment"

                let createSecondEnrollment = courseManager.CreateEnrollment student.StudentId course2.CourseId
                Expect.isOk createSecondEnrollment "Could not create second enrollment"

                let courses = courseManager.GetCourses student.StudentId
                Expect.isOk courses "Could not get courses for student"

                let coursesList = courses.OkValue
                Expect.hasLength coursesList 2 "Expected two courses"
                Expect.contains coursesList course1 "Student should be enrolled in Math"
                Expect.contains coursesList course2 "Student should be enrolled in Science"
            }

        testCaseAsync "get students enrolled in a course" <| async {
            setUp()
            let course = Course.MkCourse "Math" 10
            let student1 = Student.MkStudent "John" 3
            let student2 = Student.MkStudent "Jane" 3
            let _ = courseManager.AddCourse course
            let _ = courseManager.AddStudent student1
            let _ = courseManager.AddStudent student2

            let _ = courseManager.CreateEnrollment student1.StudentId course.CourseId
            let _ = courseManager.CreateEnrollment student2.StudentId course.CourseId

            let students = courseManager.GetStudentsEnrolledInACourse course.CourseId
            Expect.isOk students "Could not get students for course"

            let studentsList = students.OkValue
            Expect.hasLength studentsList 2 "Expected two students"
            Expect.contains studentsList student1 "Student John should be enrolled"
            Expect.contains studentsList student2 "Student Jane should be enrolled"
        }

        testCaseAsync "get enrollments for a course" <| async {
            setUp()
            let course = Course.MkCourse "Math" 10
            let student1 = Student.MkStudent "John" 3
            let student2 = Student.MkStudent "Jane" 3
            let _ = courseManager.AddCourse course
            let _ = courseManager.AddStudent student1
            let _ = courseManager.AddStudent student2

            let _ = courseManager.CreateEnrollment student1.StudentId course.CourseId
            let _ = courseManager.CreateEnrollment student2.StudentId course.CourseId

            let enrollments = courseManager.GetEnrollmentsForCourse course.CourseId
            Expect.isOk enrollments "Could not get enrollments for course"

            let enrollmentsList = enrollments.OkValue
            Expect.hasLength enrollmentsList 2 "Expected two enrollments"
        }

        testCaseAsync "get enrollments for a student" <| async {
            setUp()
            let course1 = Course.MkCourse "Math" 10
            let course2 = Course.MkCourse "Science" 10
            let student = Student.MkStudent "John" 3
            let _ = courseManager.AddCourse course1
            let _ = courseManager.AddCourse course2
            let _ = courseManager.AddStudent student

            let _ = courseManager.CreateEnrollment student.StudentId course1.CourseId
            let _ = courseManager.CreateEnrollment student.StudentId course2.CourseId

            let enrollments = courseManager.GetEnrollments student.StudentId
            Expect.isOk enrollments "Could not get enrollments for student"

            let enrollmentsList = enrollments.OkValue
            Expect.hasLength enrollmentsList 2 "Expected two enrollments"
        }

        testCase "enroll a student to a course" <| fun _ ->
            setUp ()
            let course = Course.MkCourse "Math" 10
            let student = Student.MkStudent"John" 3
            let courseCreated = courseManager.AddCourse course
            let studentCreated = courseManager.AddStudent student
            
            Expect.isOk courseCreated "Course creation failed"
            Expect.isOk studentCreated "Student creation failed"

            let enrollmentResult = courseManager.CreateEnrollment student.StudentId course.CourseId
            Expect.isOk enrollmentResult "Enrollment failed"

            let enrollments = courseManager.GetEnrollments()
            Expect.isOk enrollments "Could not get enrollments"
            
            let enrollmentsList = enrollments.OkValue.Enrollments
            Expect.hasLength enrollmentsList 1 "Enrollment was not recorded"
            let recordedEnrollment = List.head enrollmentsList
            Expect.equal recordedEnrollment.StudentId student.StudentId "Student ID does not match"
            Expect.equal recordedEnrollment.CourseId course.CourseId "Course ID does not match"
        
        testCaseTask "enroll a student to a course and retrieve the related enrollment events" <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse "Math" 10
                let student = Student.MkStudent"John" 3
                let courseCreated = courseManager.AddCourse course
                let studentCreated = courseManager.AddStudent student
                
                Expect.isOk courseCreated "Course creation failed"
                Expect.isOk studentCreated "Student creation failed"

                let enrollmentResult = courseManager.CreateEnrollment student.StudentId course.CourseId

                let! events =
                    courseManager.GetAllEnrollmentEvents()
                
                Expect.isOk events "Could not get enrollment events"
                
                let eventsList = events.OkValue
                Expect.hasLength eventsList 1 "Enrollment event was not recorded"
                
                let actualEvent = List.head eventsList
                match actualEvent with
                | EnrollmentEvents.EnrollmentAdded item ->
                    Expect.equal item.StudentId student.StudentId "Student ID does not match"
                    Expect.equal item.CourseId course.CourseId "Course ID does not match"
                | _ -> failwith "Unexpected event"
            }
            
        testCaseTask "enroll a student to a course and retrieve the related enrollment events 2" <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse "Math" 10
                let student = Student.MkStudent"John" 3
                let courseCreated = courseManager.AddCourse course
                let studentCreated = courseManager.AddStudent student
                
                Expect.isOk courseCreated "Course creation failed"
                Expect.isOk studentCreated "Student creation failed"

                let enrollmentResult = courseManager.CreateEnrollment student.StudentId course.CourseId

                let! events =
                    courseManager.GetAllEnrollmentEvents2()
                
                Expect.isOk events "Could not get enrollment events"
                
                let eventsList = events.OkValue
                Expect.hasLength eventsList 1 "Enrollment event was not recorded"
                
                let actualEvent = List.head eventsList
                match actualEvent with
                | (_, EnrollmentEvents.EnrollmentAdded item) ->
                    Expect.equal item.StudentId student.StudentId "Student ID does not match"
                    Expect.equal item.CourseId course.CourseId "Course ID does not match"
                | _ -> failwith "Unexpected event"
            }
            
        testCaseTask "enroll a student to a course and retrieve the related enrollment events 3" <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse "Math" 10
                let student = Student.MkStudent"John" 3
                let courseCreated = courseManager.AddCourse course
                let studentCreated = courseManager.AddStudent student
                
                Expect.isOk courseCreated "Course creation failed"
                Expect.isOk studentCreated "Student creation failed"
                
                let enrollmentResult = courseManager.CreateEnrollment student.StudentId course.CourseId

                let! events = courseManager.GetAllEnrollmentEvents3()
            
                let enrollmentResult = courseManager.CreateEnrollment student.StudentId course.CourseId
                Expect.isOk events "Could not get enrollment events"
                
                let eventsList = events.OkValue
                Expect.hasLength eventsList 1 "Enrollment event was not recorded"
                
                let (_, _, actualEvent) = eventsList.Item 0
                match actualEvent with
                | EnrollmentEvents.EnrollmentAdded item ->
                    Expect.equal item.StudentId student.StudentId "Student ID does not match"
                    Expect.equal item.CourseId course.CourseId "Course ID does not match"
                | _ -> failwith "Unexpected event"
            }
        
        testCaseTask "create a course and then retrieve the related snapshot by means of eventStore direct access"  <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse "Math" 10
                let courseCreated = courseManager.AddCourse course
            
                let! snapshot = pgEventStore.TryGetLastAggregateSnapshotAsync (CourseAggregate.Version, CourseAggregate.StorageName, course.CourseId.Id)
                Expect.isOk snapshot "Could not get snapshot"
            }
       
        testCase "create a course and get the relate aggregateId from the EventStore" <| fun _ ->
            setUp ()
            let course = Course.MkCourse "Math" 10
            let addCourse = courseManager.AddCourse course
            
            let ids = pgEventStore.GetAggregateIds CourseAggregate.Version CourseAggregate.StorageName |> Result.get
            Expect.equal ids [course.CourseId.Id] "should be equal"
        
        testCaseTask "create a course and get the related aggregateid from the EventStore Async" <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse "Math" 10
                let addCourse = courseManager.AddCourse course
                let! ids = pgEventStore.GetAggregateIdsAsync (CourseAggregate.Version, CourseAggregate.StorageName) 
                Expect.isOk ids "Could not get aggregate ids"
                Expect.equal ids.OkValue [course.CourseId.Id] "should be equal"
            }
            
        testCaseTask "create two courses and get the related aggregateIds from the EventStore Async" <| fun _ ->
            task {
                setUp ()
                let math = Course.MkCourse "Math" 10
                let english = Course.MkCourse "English" 10
                let addCourses = courseManager.AddCourses [|math; english|]
                let! ids = pgEventStore.GetAggregateIdsAsync (CourseAggregate.Version, CourseAggregate.StorageName)
                Expect.isOk ids "Could not get aggregate ids"
                Expect.equal ids.OkValue.Length 2 "should be true"
                Expect.isTrue (ids.OkValue |> List.contains math.CourseId.Id) "should be true"
                Expect.isTrue (ids.OkValue |> List.contains english.CourseId.Id) "should be true"
            }
            
        testCaseTask "there are no courses and therefore the aggregateIds returned is empty" <| fun _ ->
            task {
                setUp ()
                let! ids =
                    pgEventStore.GetAggregateIdsAsync (CourseAggregate.Version, CourseAggregate.StorageName)
                Expect.isOk ids "Could not get aggregate ids"
                Expect.isEmpty ids.OkValue "should be empty"    
            }
            
        testCaseTask "create a course and get the related aggregateid from StateView Async" <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse "Math" 10
                let addCourse = courseManager.AddCourse course
                let! states =
                    StateView.getAggregateStatesInATimeIntervalAsync<CourseAggregate, CourseEvents, string> 
                        pgEventStore
                        DateTime.MinValue
                        DateTime.MaxValue
                        None
                Expect.isOk states  "Could not get aggregate states"   
                Expect.equal states.OkValue.Length 1 "should be 1"
            }

        testCase "Sanitization How-To: Course stream with corrupted event is healed via CourseNoOp" <| fun _ ->
            setUp ()
            let math = Course.MkCourse "Math" 10
            let addCourse = courseManager.AddCourse math
            Expect.isOk addCourse "Course created"
            
            // Inject an invalid event directly into the course event stream:
            // e.g. renaming to the exact same name fails validation
            let invalidEvent = (CourseEvents.Renamed "Math").Serialize
            let injectRes = pgEventStore.AddAggregateEventsMd 0 CourseAggregate.Version CourseAggregate.StorageName math.CourseId.Id "test" [invalidEvent]
            Expect.isOk injectRes "Injected raw event"
            
            // Invalidate cache so viewer is forced to replay from the event store
            AggregateCache3.Instance.Clean math.CourseId.Id
            
            // Replay/State retrieval must now FAIL under strict unforgiving evolve
            let stateBefore = courseViewer math.CourseId.Id
            Expect.isError stateBefore "Unforgiving evolve halts on invalid event"
            
            // Execute Sanitization using CourseNoOp
            let sanitizeRes = 
                Sharpino.Sanitizer.sanitizeAggregateStream<CourseAggregate, CourseEvents, string> 
                    pgEventStore 
                    math.CourseId.Id 
                    CourseNoOp 
                    None
            Expect.isOk sanitizeRes "Sanitization should succeed"
            let report = sanitizeRes |> Result.get
            Expect.isFalse report.IsClean "Stream was repaired"
            Expect.equal report.Actions.Length 1 "Exactly 1 corrupted event was patched to CourseNoOp"
            
            // Verify: Course state now evolves cleanly!
            let stateAfter = courseViewer math.CourseId.Id
            Expect.isOk stateAfter "Course must evolve cleanly after sanitization"
            let (_, CourseAggregate healedCourse) = stateAfter |> Result.get
            Expect.equal healedCourse.Name "Math" "Healed course retains valid state"
    ]
    |> testSequenced
