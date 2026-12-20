module Tests

open System
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open Expecto
open Sharpino
open Sharpino.Cache
open Sharpino.CommandHandler
open Sharpino.EventBroker
open Sharpino.Sample._14.Course
open Sharpino.Sample._14.CourseEvents
open Sharpino.Sample._14.CourseManager

open Sharpino.Sample._14.Details.Details
open Sharpino.Sample._14.Student
open Sharpino.Sample._14.StudentEvents
open Sharpino.Sample._14.Definitions
open Sharpino.Sample._14.Infrastructure
open Sharpino.Storage
open Sharpino.Sanitizer

open DotNetEnv


Env.Load() |> ignore
let connection = Environment.GetEnvironmentVariable("CONNECTION_STRING")

let pgEventStore:IEventStore<string> = PgStorage.PgEventStore connection

let setUp () =
    pgEventStore.Reset StudentAggregate.Version StudentAggregate.StorageName
    pgEventStore.ResetAggregateStream StudentAggregate.Version StudentAggregate.StorageName
    pgEventStore.Reset CourseAggregate.Version CourseAggregate.StorageName
    pgEventStore.ResetAggregateStream CourseAggregate.Version CourseAggregate.StorageName
    AggregateCache3.Instance.Clear()
    DetailsCache.Instance.Clear()
    
let courseViewerAsync: AggregateViewerAsync<CourseAggregate> = 
    fun (id: Guid) (cancellationToken: Option<CancellationToken>) ->
        getAggregateStorageFreshStateViewerAsync<CourseAggregate, CourseEvents, string> pgEventStore cancellationToken id 

let studentViewerAsync: AggregateViewerAsync<StudentAggregate> = 
    fun (id: Guid) (cancellationToken: Option<CancellationToken>) ->
        getAggregateStorageFreshStateViewerAsync<StudentAggregate, StudentEvents, string> pgEventStore cancellationToken id 
let courseViewer = getAggregateStorageFreshStateViewer<CourseAggregate, CourseEvents, string> pgEventStore
let studentViewer = getAggregateStorageFreshStateViewer<StudentAggregate, StudentEvents, string> pgEventStore

let courseManager = CourseManager(
                                    pgEventStore, 
                                    courseViewer, 
                                    studentViewer, 
                                    courseViewerAsync,
                                    studentViewerAsync,

                                    MessageSenders.NoSender,
                                    fun () ->
                                        StateView.getAllAggregateStates<StudentAggregate, StudentEvents, string>
                                            pgEventStore
                                 )

[<Tests>]
let tests =
    testList "samples" [
        testCase "add a course and a student" <| fun _ ->
            setUp ()
            let course = Course.MkCourse ("math", 10)
            let student = Student.MkStudent ("Jack", 3)
            let courseCreated = courseManager.AddCourse course
            let studentCreated = courseManager.AddStudent student
            Expect.isTrue courseCreated.IsOk "Course not created"
            Expect.isTrue studentCreated.IsOk "student not created"
            let courseRetrieved = courseManager.GetCourse course.CourseId
            let studentRetrieved = courseManager.GetStudent student.StudentId
            Expect.isOk courseRetrieved "Course not retrieved"
            Expect.isOk studentRetrieved "Student not retrieved"

        testCaseTask "add a course and a student async" <| fun _ ->
            task {
                setUp ()
                let course = Course.MkCourse ("math", 10)
                let student = Student.MkStudent ("Jack", 3)
                let! courseCreated = courseManager.AddCourseAsync course None 
                let! studentCreated = courseManager.AddStudentAsync student None 

                Expect.isTrue courseCreated.IsOk "Course not created"
                Expect.isTrue studentCreated.IsOk "student not created"

                let! courseRetrieved = courseManager.GetCourseAsync course.CourseId None

                let! studentRetrieved = courseManager.GetStudentAsync student.StudentId None

                Expect.isOk courseRetrieved "Course not retrieved"
                Expect.isOk studentRetrieved "Student not retrieved"
            }
          
        testCase "a student can enroll to only two courses, and they tries to enroll to the third one and it will be rejected - Ok" <| fun _ ->
            setUp ()
            let math = Course.MkCourse ("math", 10)
            let english = Course.MkCourse ("english", 10)
            let physics = Course.MkCourse ("physics", 10)
            let courseAdded = courseManager.AddMultipleCourses [|math; english; physics|]
            Expect.isOk courseAdded "Courses not created"
            let student = Student.MkStudent ("Jack", 2)
            let addStudent = courseManager.AddStudent student
            Expect.isOk addStudent "Student not created"
          
            // when
            let enrollStudentToMath = courseManager.EnrollStudentToCourse student.StudentId math.CourseId
            Expect.isOk enrollStudentToMath "Student not enrolled to math"
            let enrollStudentToEnglish = courseManager.EnrollStudentToCourse student.StudentId english.CourseId
            Expect.isOk enrollStudentToEnglish "Student non enrolled to english"
            let enrollStudentToPhysics = courseManager.EnrollStudentToCourse student.StudentId physics.CourseId
            Expect.isError enrollStudentToPhysics "Student enrolled to physics"
          
            // then
            let retrieveMath = courseManager.GetCourse math.CourseId |> Result.get
            Expect.equal retrieveMath.Students.Length 1 "should be one"
          
            let retrieveEnglish = courseManager.GetCourse english.CourseId |> Result.get
            Expect.equal retrieveEnglish.Students.Length 1 "should be one"
            let retrievePhysics = courseManager.GetCourse physics.CourseId |> Result.get
            Expect.equal retrievePhysics.Students.Length 0 "should be zero"
            let retrieveStudent = courseManager.GetStudent student.StudentId |> Result.get
            Expect.equal retrieveStudent.Courses.Length 2 "should be two"

        testCaseTask "a student can enroll to only two courses, and they tries to enroll to the third one and it will be rejected - Async" <| fun _ ->
            task {
                setUp ()
                let math = Course.MkCourse ("math", 10)
                let english = Course.MkCourse ("english", 10)
                let physics = Course.MkCourse ("physics", 10)

                let! courseAdded = courseManager.AddMultipleCoursesAsync [|math; english; physics|] None

                Expect.isOk courseAdded "Courses not created"

                let student = Student.MkStudent ("Jack", 2)
                let! addStudent = courseManager.AddStudentAsync student None
                Expect.isOk addStudent "Student not created"
            
                let! enrollStudentToMath = 
                    courseManager.EnrollStudentToCourseAsync student.StudentId math.CourseId None

                Expect.isOk enrollStudentToMath "Student not enrolled to math"

                let! enrollStudentToEnglish = courseManager.EnrollStudentToCourseAsync student.StudentId english.CourseId None

                Expect.isOk enrollStudentToEnglish "Student non enrolled to english"

                let! enrollStudentToPhysics = courseManager.EnrollStudentToCourseAsync student.StudentId physics.CourseId None

                Expect.isError enrollStudentToPhysics "Student enrolled to physics"
            
                // then
                let! retrieveMath = courseManager.GetCourseAsync math.CourseId None
                Expect.isOk retrieveMath "Course not retrieved"
                Expect.equal retrieveMath.OkValue.Students.Length 1 "should be one"
            
                let! retrieveEnglish = courseManager.GetCourseAsync english.CourseId None

                Expect.isOk retrieveEnglish "Course not retrieved"
                Expect.equal retrieveEnglish.OkValue.Students.Length 1 "should be one"
                let retrievePhysics = courseManager.GetCourse physics.CourseId |> Result.get
                Expect.equal retrievePhysics.Students.Length 0 "should be zero"
                let retrieveStudent = courseManager.GetStudent student.StudentId |> Result.get
                Expect.equal retrieveStudent.Courses.Length 2 "should be two"
            }

        testCase "enroll a student in some courses and retrieve the details of the student - Ok" <| fun _ ->
            // given
            setUp ()
            let math = Course.MkCourse ("math", 10)
            let english = Course.MkCourse ("english", 10)
            let physics = Course.MkCourse ("physics", 10)
            let courseAdded = courseManager.AddMultipleCourses [|math; english; physics|]
            Expect.isOk courseAdded "Courses not created"
            let student = Student.MkStudent ("Jack", 3)
            let addStudent = courseManager.AddStudent student
            Expect.isOk addStudent "Student not created"
          
            // when
            let enrollStudentToMath = courseManager.EnrollStudentToCourse student.StudentId math.CourseId
            Expect.isOk enrollStudentToMath "Student not enrolled to math"
            let enrollStudentToEnglish = courseManager.EnrollStudentToCourse student.StudentId english.CourseId
            Expect.isOk enrollStudentToEnglish "Student non enrolled to english"
            let enrollStudentToPhysics = courseManager.EnrollStudentToCourse student.StudentId physics.CourseId
            Expect.isOk enrollStudentToPhysics "Student not enrolled to physics"
          
            // then
            let studentDetails = courseManager.GetStudentDetails student.StudentId
            Expect.isOk studentDetails "Student details not retrieved"
            let studentDetailsValue: StudentDetails = studentDetails.OkValue
            Expect.equal studentDetailsValue.Student.Name "Jack" "Student name not retrieved"
            Expect.equal studentDetailsValue.Courses.Length 3 "Student courses not retrieved"

        testCaseTask "enroll a student in some courses and retrieve the details of the student - Async" <| fun _ ->
            task {
                // given
                setUp ()
                let math = Course.MkCourse ("math", 10)
                let english = Course.MkCourse ("english", 10)
                let physics = Course.MkCourse ("physics", 10)
                let! courseAdded = courseManager.AddMultipleCoursesAsync [|math; english; physics|] None
                Expect.isOk courseAdded "Courses not created"
                let student = Student.MkStudent ("Jack", 3)
                let! addStudent = courseManager.AddStudentAsync student None
                Expect.isOk addStudent "Student not created"
            
                // when
                let! enrollStudentToMath = courseManager.EnrollStudentToCourseAsync student.StudentId math.CourseId None
                Expect.isOk enrollStudentToMath "Student not enrolled to math"
                let! enrollStudentToEnglish = courseManager.EnrollStudentToCourseAsync student.StudentId english.CourseId None
                Expect.isOk enrollStudentToEnglish "Student non enrolled to english"
                let! enrollStudentToPhysics = courseManager.EnrollStudentToCourseAsync student.StudentId physics.CourseId None
                Expect.isOk enrollStudentToPhysics "Student not enrolled to physics"
            
                // then
                let! studentDetails = courseManager.GetStudentDetailsAsync student.StudentId None

                Expect.isOk studentDetails "Student details not retrieved"

                let studentDetailsValue: StudentDetails = studentDetails.OkValue
                Expect.equal studentDetailsValue.Student.Name "Jack" "Student name not retrieved"
                Expect.equal studentDetailsValue.Courses.Length 3 "Student courses not retrieved"
            }

        testCaseTask "enroll a student in some courses and retrieve the details of the student - Async with ct" <| fun _ ->
            task {
                // given
                setUp ()
                let math = Course.MkCourse ("math", 10)
                let english = Course.MkCourse ("english", 10)
                let physics = Course.MkCourse ("physics", 10)
                let! courseAdded = courseManager.AddMultipleCoursesAsync [|math; english; physics|] None
                Expect.isOk courseAdded "Courses not created"
                let student = Student.MkStudent ("Jack", 3)
                let! addStudent = courseManager.AddStudentAsync student None
                Expect.isOk addStudent "Student not created"
          
                // when
                let! enrollStudentToMath = courseManager.EnrollStudentToCourseAsync student.StudentId math.CourseId None
                Expect.isOk enrollStudentToMath "Student not enrolled to math"
                let! enrollStudentToEnglish = courseManager.EnrollStudentToCourseAsync student.StudentId english.CourseId None
                Expect.isOk enrollStudentToEnglish "Student non enrolled to english"
                let ct = CancellationToken.None
                let! enrollStudentToPhysics = courseManager.EnrollStudentToCourseAsync student.StudentId physics.CourseId (ct |> Some)
                Expect.isOk enrollStudentToPhysics "Student not enrolled to physics"
          
                // then
                let! studentDetails = courseManager.GetStudentDetailsAsync student.StudentId None
                Expect.isOk studentDetails "Student details not retrieved"

                let studentDetailsValue: StudentDetails = studentDetails.OkValue
                Expect.equal studentDetailsValue.Student.Name "Jack" "Student name not retrieved"
                Expect.equal studentDetailsValue.Courses.Length 3 "Student courses not retrieved"
            }

        testCase "enroll a student in a course, then retrieve the details, then enroll it in another course and finally refresh the details using warmup ()" <| fun _ ->
            setUp ()
            let math = Course.MkCourse ("math", 10)
            let english = Course.MkCourse ("english", 10)
            let physics = Course.MkCourse ("physics", 10)
            let courseAdded = courseManager.AddMultipleCourses [|math; english; physics|]
            Expect.isOk courseAdded "Courses not created"
            let student = Student.MkStudent ("Jack", 3)
            let addStudent = courseManager.AddStudent student
            Expect.isOk addStudent "Student not created"
          
            // when
            let studentDetails = courseManager.GetStudentDetails student.StudentId
            Expect.isOk studentDetails "Student details not retrieved"
            let studentDetailsValue: StudentDetails = studentDetails.OkValue
            Expect.equal studentDetailsValue.Student.Name "Jack" "Student name not retrieved"
            Expect.equal studentDetailsValue.Courses.Length 0 "Student courses not retrieved"
          
            // when
            let enrollStudentToMath = courseManager.EnrollStudentToCourse student.StudentId math.CourseId
            Expect.isOk enrollStudentToMath "Student not enrolled to math"
          
            // then
            printf "studentId: %A\n" student.StudentId
            printf "courseId: %A\n" math.CourseId
          
            let studentDetailsRefreshed = courseManager.GetStudentDetails student.StudentId
            Expect.isOk studentDetailsRefreshed "Student details not refreshed"
            Thread.Sleep 1000
            Expect.equal studentDetailsRefreshed.OkValue.Student.Name "Jack" "Student name not refreshed"
            Expect.equal studentDetailsRefreshed.OkValue.Courses.Length 1 "Student courses not refreshed"
      
        testCase "enroll a student to a course,
                  then retrieve the details,
                  then change the student name and the existing instance retrieved from the cache is updated - Ok" <| fun _ ->
           setUp ()
           let math = Course.MkCourse ("math", 10)
           let english = Course.MkCourse ("english", 10)
           let physics = Course.MkCourse ("physics", 10)
           let courseAdded = courseManager.AddMultipleCourses [|math; english; physics|]
           Expect.isOk courseAdded "Courses not created"
           let student = Student.MkStudent ("Jack", 3)
           let addStudent = courseManager.AddStudent student
           Expect.isOk addStudent "Student not created"
          
           // when
           let studentDetails = courseManager.GetStudentDetails student.StudentId
           Expect.isOk studentDetails "Student details not retrieved"
           let studentDetailsValue: StudentDetails = studentDetails.OkValue
           Expect.equal studentDetailsValue.Student.Name "Jack" "Student name not retrieved"
           Expect.equal studentDetailsValue.Courses.Length 0 "Student courses not retrieved"
          
           let renameStudent = courseManager.RenameStudent (student.StudentId, "John")
           Expect.isOk renameStudent "Student not renamed"
          
           // then
           let retrieveDetailsAgain = courseManager.GetStudentDetails student.StudentId
           let studentDetailsValueAgain: StudentDetails = retrieveDetailsAgain.OkValue
           Expect.equal studentDetailsValueAgain.Student.Name "John" "Student name not retrieved"
       
        testCase "enroll a student to a course, then retrieve the details, then change the course name etc... - Ok" <| fun _ ->
           setUp ()
           let math = Course.MkCourse ("math", 10)
           let english = Course.MkCourse ("english", 10)
           let physics = Course.MkCourse ("physics", 10)
           let courseAdded = courseManager.AddMultipleCourses [|math; english; physics|]
           Expect.isOk courseAdded "Courses not created"
           let student = Student.MkStudent ("Jack", 3)
           let addStudent = courseManager.AddStudent student
           Expect.isOk addStudent "Student not created"
          
           // when
           let enrollStudentToMath = courseManager.EnrollStudentToCourse student.StudentId math.CourseId
           Expect.isOk enrollStudentToMath "Student not enrolled to math"
          
           let studentDetails = courseManager.GetStudentDetails student.StudentId
           Expect.isOk studentDetails "Student details not retrieved"
           let studentDetailsValue: StudentDetails = studentDetails.OkValue
           Expect.equal studentDetailsValue.Student.Name "Jack" "Student name not retrieved"
           Expect.equal studentDetailsValue.Courses.Length 1 "Student courses not retrieved"
          
           let renameCourse = courseManager.RenameCourse (math.CourseId, "mathematics")
           Expect.isOk renameCourse "Course not renamed"
          
           let studentDetailsAgain = courseManager.GetStudentDetails student.StudentId
           let studentDetailsValueAgain: StudentDetails = studentDetailsAgain.OkValue
           Expect.equal studentDetailsValueAgain.Student.Name "Jack" "Student name not retrieved"
           Expect.equal studentDetailsValueAgain.Courses.Length 1 "Student courses not retrieved"
           Expect.equal studentDetailsValueAgain.Courses.Head.Name "mathematics" "Course name not retrieved"
      
        testCase "create a course, get its details, rename the course and the details are refreshed - Ok" <| fun _ ->
           // given
           setUp ()
           let course = Course.MkCourse ("Math", 10)
           let courseAdded = courseManager.AddCourse course
           let (Ok courseDetail) = courseManager.GetCourseDetails course.CourseId

           Expect.equal courseDetail.Course.Name "Math" "should be ok"
          
           // when
           let renameCourse = courseManager.RenameCourse (course.CourseId, "Mathematics")
           Expect.isOk renameCourse "course not renamed"
          
           // then
           let (Ok courseDetailsRetrieved) = courseManager.GetCourseDetails course.CourseId
           Expect.equal courseDetailsRetrieved.Course.Name "Mathematics" "should be equal"
       
        testCase "create two courses,
                   create a student subscribe the student to one course, then retrieve
                   the student details and then subscribe to the second course. The details should
                   be updated"  <| fun _ ->
            
            setUp ()
            let math = Course.MkCourse ("Math", 10)
            let english = Course.MkCourse ("English", 10)
            let john = Student.MkStudent ("John", 3)
            let courseAdded = courseManager.AddMultipleCourses [|math; english|]
            let studentAdded = courseManager.AddStudent john
            let enrollStudentToMath = courseManager.EnrollStudentToCourse john.StudentId math.CourseId
            Expect.isOk enrollStudentToMath "Student not enrolled to math"
            let studentDetails = courseManager.GetStudentDetails john.StudentId
            Expect.isOk studentDetails "Student details not retrieved"
            let studentDetailsValue: StudentDetails = studentDetails.OkValue
            Expect.equal studentDetailsValue.Student.Name "John" "Student name not retrieved"
            Expect.equal studentDetailsValue.Courses.Length 1 "Student courses not retrieved"
         
            let enrollStudentToEnglish = courseManager.EnrollStudentToCourse john.StudentId english.CourseId
            Expect.isOk enrollStudentToEnglish "Student not enrolled to english"
            let studentDetailsAgain = courseManager.GetStudentDetails john.StudentId
            let studentDetailsValueAgain: StudentDetails = studentDetailsAgain.OkValue
            Expect.equal studentDetailsValueAgain.Student.Name "John" "Student name not retrieved"
            Expect.equal studentDetailsValueAgain.Courses.Length 2 "Student courses not retrieved"
         
        testCase "create two courses, create a student, subscribe the student to both the courses, then
                  rename both the courses and verify that the student details update both the course names " <| fun _ ->
            // given
            setUp ()
            let math = Course.MkCourse ("Math", 10)
            let english = Course.MkCourse ("English", 10)
            let john = Student.MkStudent ("John", 3)
            let courseAdded = courseManager.AddMultipleCourses [|math; english|]
            let studentAdded = courseManager.AddStudent john
            let enrollStudentToMath = courseManager.EnrollStudentToCourse john.StudentId math.CourseId
            Expect.isOk enrollStudentToMath "Student not enrolled to math"
            let enrollStudentToEnglish = courseManager.EnrollStudentToCourse john.StudentId english.CourseId
            Expect.isOk enrollStudentToEnglish "Student not enrolled to english"
            let studentDetails = courseManager.GetStudentDetails john.StudentId
            let coursesNames = studentDetails.OkValue.Courses |> List.map (fun c -> c.Name)
            Expect.equal coursesNames ["Math"; "English"] "should be equal"
         
            // when
            let renameMath = courseManager.RenameCourse (math.CourseId, "Mathematics")
            let renameEnglish = courseManager.RenameCourse (english.CourseId, "English reading")
        
            // then 
            let studentDetailsAgain = courseManager.GetStudentDetails john.StudentId
            let coursesNamesAgain = studentDetailsAgain.OkValue.Courses |> List.map (fun c -> c.Name)
            Expect.equal coursesNamesAgain ["Mathematics"; "English reading"] "should be equal"
     
        testCase "create two courses, two students, subscribe both the students to both the courses, then
                  retrieve both the students details, and at the end rename both the courses and
                  finally retrieve again the student details varifying that for both the renaming of
                  the courses actuall happen" <| fun _ ->
            setUp ()
            let math = Course.MkCourse ("Math", 10)
            let english = Course.MkCourse ("English", 10)
            let john = Student.MkStudent ("John", 3)
            let jack = Student.MkStudent ("Jack", 3)
         
            let addJohn = courseManager.AddStudent john
            let addJack = courseManager.AddStudent jack
            let addMath = courseManager.AddCourse math
            let addEnglish = courseManager.AddCourse english
         
            let enrollJohnToMath = courseManager.EnrollStudentToCourse john.StudentId math.CourseId
            let enrollJohnToEnglish = courseManager.EnrollStudentToCourse john.StudentId english.CourseId
            let enrollJackToMath = courseManager.EnrollStudentToCourse jack.StudentId math.CourseId
            let enrollJackToEnglish = courseManager.EnrollStudentToCourse jack.StudentId english.CourseId

            let (Ok johnDetails) = courseManager.GetStudentDetails john.StudentId
            let (Ok jackDetails) = courseManager.GetStudentDetails jack.StudentId

            let johnCourses = johnDetails.Courses |> List.map (fun c -> c.Name)
            Expect.equal johnCourses ["Math"; "English"] "should be equal"
         
            let jackCourses = jackDetails.Courses |> List.map (fun c -> c.Name)
            Expect.equal jackCourses ["Math"; "English"] "should be equal"
       
            let renameMath = courseManager.RenameCourse (math.CourseId, "Mathematics")
            let renameEnglish = courseManager.RenameCourse (english.CourseId, "English reading")
         
            let (Ok johnDetails2) = courseManager.GetStudentDetails john.StudentId
            let (Ok jackDetails2) = courseManager.GetStudentDetails jack.StudentId

            let johnCourses2 = johnDetails2.Courses |> List.map (fun c -> c.Name)
            Expect.equal johnCourses2 ["Mathematics"; "English reading"] "should be equal"
         
            let jackCourses2 = jackDetails2.Courses |> List.map (fun c -> c.Name)
            Expect.equal jackCourses2 ["Mathematics"; "English reading"] "should be equal"
         
        testCase "add and remove a student using details, verify that it is not available in the detailcache anymore - Ok" <| fun _ ->
            setUp ()
            // given
            let john = Student.MkStudent ("John", 3)
            let addJohn = courseManager.AddStudent john
            Expect.isOk addJohn "john not added"
          
            // when
            let removeJohn = courseManager.DeleteStudent john.StudentId

            // then
            let retrieveJohn = courseManager.GetStudent john.StudentId
            Expect.isError retrieveJohn "john should not be retrieved"
          
        testCase "add a student, materialize a details of it, then remove the student, verify the details are not retrieved anymore - Ok"   <| fun _ ->
            setUp ()
            let john = Student.MkStudent ("John", 3)
            let addJohn = courseManager.AddStudent john
            let (Ok johnDetails) = courseManager.GetStudentDetails john.StudentId
            let removeJohn = courseManager.DeleteStudent john.StudentId
            let retrieveJohnDetails = courseManager.GetStudentDetails john.StudentId
            Expect.isError retrieveJohnDetails "john details should not be retrieved"
       
        testCase "when a student is deleted then they are unsubscribed from any course where they are enrolled - Ok " <| fun _ ->
            setUp ()
            let john = Student.MkStudent ("John", 3)
            let addJohn = courseManager.AddStudent john
            let math = Course.MkCourse ("Math", 10)
            let addMath = courseManager.AddCourse math
            let enrollJohnToMath = courseManager.EnrollStudentToCourse john.StudentId math.CourseId

            let removeJohn = courseManager.DeleteStudent john.StudentId
            let retrieveJohnDetails = courseManager.GetStudentDetails john.StudentId
            Expect.isError retrieveJohnDetails "john details should not be retrieved"
          
            let retrieveCourse = courseManager.GetCourse math.CourseId
            let courseDetails = retrieveCourse.OkValue
            let students = courseDetails.Students
            Expect.equal students [] "students should be empty"
          
        testCase "when a student is enrolled then the courseDetails should include that student, when the student is removed it will disappear - Ok " <| fun _ ->
            setUp ()
            let john = Student.MkStudent ("John", 3)
            let addJohn = courseManager.AddStudent john
            let math = Course.MkCourse ("Math", 10)
            let addMath = courseManager.AddCourse math
            let enrollJohnToMath = courseManager.EnrollStudentToCourse john.StudentId math.CourseId

            let (Ok courseDetails) = courseManager.GetCourseDetails math.CourseId

            let students = courseDetails.Students
            Expect.equal students.Length 1 "students enrolled should be len 1"
          
            let removeJohn = courseManager.DeleteStudent john.StudentId
            Expect.isOk removeJohn "john should be removed"
          
            let (Ok courseDetails2) = courseManager.GetCourse math.CourseId
            Expect.equal courseDetails2.Students.Length 0 "students enrolled should be len 0"

        testCase "Add two students and retrieve both in one shot, async " <| fun _ ->
            setUp ()
            Expect.isTrue true "true"

            let john = Student.MkStudent ("John", 3)
            let jack = Student.MkStudent ("Jack", 3)
            let addJohn = courseManager.AddStudent john
            let addJack = courseManager.AddStudent jack

            let students = 
                courseManager.GetStudentsAsync [john.StudentId; jack.StudentId] None
                |> Async.AwaitTask
                |> Async.RunSynchronously

            Expect.isOk students "students should be retrieved"
            Expect.equal students.OkValue.Length 2 "students should be 2"

        // placeholder
        testCase "Sanitization How-To: Course stream with corrupted event is healed via CourseNoOp" <| fun _ ->
            setUp ()
            let math = Course.MkCourse ("Math", 10)
            let courseAdded = courseManager.AddCourse math
            Expect.isOk courseAdded "Course created"
            
            // Inject an invalid event directly into the course event stream:
            // e.g. invalid rename to the exact same name (fails domain validation)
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
    
    
    
