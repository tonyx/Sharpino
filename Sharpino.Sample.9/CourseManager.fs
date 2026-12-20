module Sharpino.Sample._9.CourseManager

open System.Threading.Tasks
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.Sample._9.Balance
open Sharpino.Sample._9.BalanceCommands
open Sharpino.Sample._9.BalanceEvents
open Sharpino.Sample._9.Course
open Sharpino.Sample._9.CourseEvents
open Sharpino.Sample._9.CourseCommands
open Sharpino.Sample._9.Student
open Sharpino.Sample._9.StudentEvents
open Sharpino.Sample._9.StudentCommands
open Sharpino.Sample._9.Teacher
open Sharpino.Sample._9.TeacherEvents
open Sharpino.Sample._9.Infrastructure
open Sharpino.Storage
open Sharpino
open System
open System.Threading

type CourseManager
    (eventStore: IEventStore<string>,
     courseViewer: AggregateViewer<CourseAggregate>,
     historyCourseViewer: AggregateViewer<CourseAggregate>,
     studentViewer: AggregateViewer<StudentAggregate>,
     balanceViewer: AggregateViewer<BalanceAggregate>,
     teacherViewer: AggregateViewer<TeacherAggregate>,
     initialBalance: Balance,
     messageSenders: MessageSenders
    ) =
   
    do
        let initialized =
            runInit<BalanceAggregate, BalanceEvents, string> eventStore messageSenders (BalanceAggregate initialBalance)
        match initialized with
        | Error e -> raise (Exception $"Could not initialize balance. Error: {e}")
        | Ok _ -> ()
        
    member this.Balance =
        result
            {
                let! (_, BalanceAggregate balance) = balanceViewer initialBalance.Id
                return balance
            }
    
    member this.AddStudent (student: Student) =
        result
            {
                return!
                    runInit<StudentAggregate, StudentEvents, string> eventStore messageSenders (StudentAggregate student)
            }
    
    member this.AddTeacher (teacher: Teacher) =
        result
            {
                return!
                    runInit<TeacherAggregate, TeacherEvents, string> eventStore messageSenders (TeacherAggregate teacher)
            }
    member this.GetTeacher (id: Guid) =
        result
            {
                let! (_, TeacherAggregate teacher) = teacherViewer id
                return teacher
            }
    
    member this.GetHistoryCourse (id: Guid) =
        result
            {
                let! (_, CourseAggregate course) = historyCourseViewer id
                return course
            }        
    
    member this.DeleteTeacher (id: Guid) =
        result
            {
                let! teacher = this.GetTeacher id
                return!
                    runDelete<TeacherAggregate, TeacherEvents, string> eventStore messageSenders id (fun (TeacherAggregate teacher) -> teacher.Courses.Length = 0)
            }
            
    member this.AddTeacherToCourse (teacherId: Guid, courseId: Guid) =
        result
            {
                let! _, CourseAggregate course = courseViewer courseId
                let! _, TeacherAggregate teacher = teacherViewer teacherId
                let assignTeacherToCourse = TeacherCommands.AddCourse course.Id
                let assignCourseToTeacher = CourseCommands.AddTeacher teacher.Id
                return!
                    runTwoAggregateCommands<TeacherAggregate, TeacherEvents, CourseAggregate, CourseEvents, string>
                        teacherId courseId eventStore messageSenders assignTeacherToCourse assignCourseToTeacher
            }        
   
    member this.AddTeacherToCourseConsideringIncompatibilities2 (teacherId: Guid, courseId: Guid, crossAggregatesConstraint) =
        taskResult
            {
                let! _, CourseAggregate course = courseViewer courseId
                let! _, TeacherAggregate teacher = teacherViewer teacherId
                let assignTeacherToCourse = TeacherCommands.AddCourse course.Id
                let assignCourseToTeacher = CourseCommands.AddTeacher teacher.Id
                let! result =
                    forceRunTwoNAggregateCommandsMdAsync2<TeacherAggregate, TeacherEvents, CourseAggregate, CourseEvents, string>
                        [teacherId] [courseId] eventStore messageSenders "md" [assignTeacherToCourse] [assignCourseToTeacher] crossAggregatesConstraint None
                return result 
            }
            
    member this.GetStudent (id: Guid) =
        result
            {
                let! (_, StudentAggregate student) = studentViewer id
                return student
            }
    
    member this.AddCourse (course: Course) =
        result
            {
                let foundCourseCreation = BalanceCommands.PayCourseCreationFee course.Id
                return!
                    runInitAndAggregateCommand<BalanceAggregate, BalanceEvents, CourseAggregate, string> initialBalance.Id eventStore messageSenders (CourseAggregate course) foundCourseCreation
            }
    member this.AddCourseAsync (course: Course, ?ct: CancellationToken) =
        taskResult
            {
                let ct = defaultArg ct CancellationToken.None
                let foundCourseCreation = BalanceCommands.PayCourseCreationFee course.Id
                let! result =
                    runInitAndAggregateCommandMdAsync<BalanceAggregate, BalanceEvents, CourseAggregate, string> initialBalance.Id eventStore messageSenders (CourseAggregate course) "md" foundCourseCreation (Some ct)
                return result
            }
    
    member this.GetCourse (id: Guid) =
        result
            {
                let! (_, CourseAggregate course) = courseViewer id
                return course
            }
            
    member this.DeleteCourse (id: Guid) =
        result
            {
                let! course = this.GetCourse id
                let payCourseCancellationFees = BalanceCommands.PayCourseCancellationFee id
                do!
                    course.Students.Length = 0
                    |> Result.ofBool "can't delete"
                 
                match course.Teachers with
                | [] ->
                    return!
                        runDeleteAndAggregateCommandMd<CourseAggregate, CourseEvents, BalanceAggregate, BalanceEvents, string>
                            eventStore messageSenders "metadata" id initialBalance.Id payCourseCancellationFees (fun (CourseAggregate course) -> course.Students.Length = 0)
                
                | teacherIds ->
                    let unsubscribeTeacherFromCourses: List<AggregateCommand<TeacherAggregate, TeacherEvents>> =
                        teacherIds
                        |> List.map (fun _ -> TeacherCommands.RemoveCourse id)
                    return!
                        runDeleteAndTwoNAggregateCommandsMd<CourseAggregate, CourseEvents, BalanceAggregate, BalanceEvents, TeacherAggregate, TeacherEvents, string>
                            eventStore
                            messageSenders
                            "metadata"
                            id
                            [initialBalance.Id]
                            teacherIds
                            [payCourseCancellationFees]
                            unsubscribeTeacherFromCourses
                            (fun (CourseAggregate course) -> course.Students.Length = 0)
            }
            
    member this.DeleteStudent (id: Guid) =
        result
            {
                let! student = this.GetStudent id
                return!
                    runDelete<StudentAggregate, StudentEvents, string> eventStore messageSenders id (fun (StudentAggregate student) -> student.Courses.Length = 0)
            }
             
    member this.SubscribeStudentToCourse (studentId: Guid) (courseId: Guid) =
        result
            {
                let! student = this.GetStudent studentId
                let! course = this.GetCourse courseId
                let addCourseToStudent = StudentCommands.AddCourse courseId
                let addStudentToCourse = CourseCommands.AddStudent studentId
                return!
                    runTwoAggregateCommands studentId courseId eventStore messageSenders addCourseToStudent addStudentToCourse
            }
            
