namespace Sharpino.Sample._14

open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Microsoft.Extensions.Logging
open Sharpino.Cache
open Sharpino.CommandHandler
open Sharpino.Core

open Sharpino.EventBroker
open Sharpino.Sample._14.Course
open Sharpino.Sample._14.CourseEvents
open Sharpino.Sample._14.CourseCommands
open Sharpino.Sample._14.Definitions
open Sharpino.Sample._14.Student
open Sharpino.Sample._14.StudentEvents
open Sharpino.Sample._14.StudentCommands
open Sharpino.Sample._14.Details.Details
open Sharpino.Sample._14.Infrastructure
open Sharpino.Storage
open Sharpino
open System
open System.Threading
open System.Threading.Tasks

module CourseManager =
    type CourseManager
        (
            eventStore: IEventStore<string>,
            courseViewer: AggregateViewer<CourseAggregate>,
            studentViewer: AggregateViewer<StudentAggregate>,
            courseViewerAsync: AggregateViewerAsync<CourseAggregate>,
            studentViewerAsync: AggregateViewerAsync<StudentAggregate>,
            messageSenders: MessageSenders,
            allStudentsAggregateStatesViewer: unit -> Result<(Definitions.EventId * StudentAggregate) list, string>
        )
        =
        member this.AddStudent (student: Student) =
            result
                {
                    return!
                        runInit<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (StudentAggregate student)
                }

        member this.AddStudentAsync (student: Student) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    return!
                        runInitAsync<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (StudentAggregate student)
                        cancellationToken
                }
        
        member this.AddMultipleStudents (students: Student[]) =
            result
                {
                    return!
                        runMultipleInit<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (students |> Array.map StudentAggregate)
                }

        member this.AddMultipleStudentsAsync (students: Student[]) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    return!
                        runMultipleInitAsync<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (students |> Array.map StudentAggregate)
                        cancellationToken
                }
        
        member this.AddMultipleCourses (courses: Course[]) =
            result
                {
                    return!
                        runMultipleInit<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (courses |> Array.map CourseAggregate)
        }        

        member this.AddMultipleCoursesAsync (courses: Course[]) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    return!
                        runMultipleInitAsync<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (courses |> Array.map CourseAggregate)
                        cancellationToken
                }
        
        member this.GetStudent (id: StudentId)  =
            result
                {
                    let! _, StudentAggregate student = studentViewer id.Id
                    return student
                }

        member this.GetStudentAsync (id: StudentId) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    let! _, StudentAggregate student = studentViewerAsync id.Id cancellationToken
                    return student
                }
        
        member this.GetCourseDetails (id: CourseId) : Result<CourseDetails, string> =
            this.GetCourseDetailsAsync id None 
            |> Async.AwaitTask 
            |> Async.RunSynchronously

        member this.GetCourseDetailsAsync (id: CourseId) (cancellationToken: Option<CancellationToken>) : Task<Result<CourseDetails, string>> =
            let detailsBuilder =
                fun (ct: option<CancellationToken>) ->
                    let refresher =
                        fun (ct: Option<CancellationToken>) ->
                            taskResult {
                                let! (course: Course) = this.GetCourseAsync id ct
                                let! (students: List<Student>) = this.GetStudentsAsync course.Students ct
                                return course, students
                            }
                    taskResult {
                        let! course, students = refresher ct
                        return
                            (
                                {
                                    Course = course
                                    Students = students
                                    Refresher = refresher
                                } :> RefreshableAsync<_>
                                ,
                                id.Id:: (students |> List.map _.StudentId.Id)
                            )
                    }
            let key = DetailsCacheKey.OfType typeof<CourseDetails> id.Id
            StateView.getRefreshableDetailsTaskResultAsync<CourseDetails> detailsBuilder key cancellationToken
        
        member this.GetStudentDetails (id: StudentId) =
            this.GetStudentDetailsAsync id None 
            |> Async.AwaitTask 
            |> Async.RunSynchronously

        member this.GetStudentDetailsAsync (id: StudentId) (cancellationToken: Option<CancellationToken>) =
            let detailsBuilder =
                // todo: femove the need to pass a ct that is not even used as here. 
                fun (ct: Option<CancellationToken>) ->
                    let refresher =
                        fun (ct: Option<CancellationToken>) ->
                            taskResult {
                                let! student = 
                                    this.GetStudentAsync id ct

                                let! courses = 
                                    this.GetCoursesAsync (student.Courses |> Array.ofList) ct

                                return
                                    student, courses
                            }
                    taskResult
                        {
                            let! student, courses = refresher ct
                            return (
                                {
                                    Student = student
                                    Courses = courses
                                    Refresher = refresher
                                } :> RefreshableAsync<_>
                                ,
                                id.Id:: (courses |> List.map _.CourseId.Id)
                            )
                        }
            let key = DetailsCacheKey.OfType typeof<StudentDetails> id.Id
            StateView.getRefreshableDetailsTaskResultAsync<StudentDetails> detailsBuilder key cancellationToken

        member this.GetStudents (ids: List<StudentId>) =
            result
                {
                    let!
                        students =
                            ids
                            |> List.traverseResultM (fun id -> studentViewer id.Id |> Result.map (snd >> fun (StudentAggregate s) -> s))
                    return students
                }

        member this.GetStudentsAsync (ids: List<StudentId>) (cancellationToken: Option<CancellationToken>) : Task<Result<List<Student>, string>> =
            taskResult
                {
                    let!
                        (students: List<Student>) =
                            ids
                            |> List.traverseTaskResultM (fun id -> studentViewerAsync id.Id cancellationToken |> TaskResult.map (snd >> fun (StudentAggregate s) -> s)) 
                    return students
                }
        
        member this.GetAllStudents () =
            result
                {
                    let! students = allStudentsAggregateStatesViewer()
                    return (students |>> (snd >> fun (StudentAggregate s) -> s))
                }
            
        member this.AddCourse (course: Course) =
            result
                {
                    return!
                        runInit<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (CourseAggregate course)
                }
        member this.AddCourseAsync (course: Course) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    return!
                        runInitAsync<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (CourseAggregate course)
                        cancellationToken
                }
        
        member this.GetCourse (id: CourseId): Result<Course, string> =
            result
                {
                    let! _, CourseAggregate course = courseViewer id.Id
                    return course
                }

        member this.GetCourseAsync (id: CourseId) (cancellationToken: Option<CancellationToken>) : Task<Result<Course, string>> =
            taskResult
                {
                    let! (_, CourseAggregate course) = courseViewerAsync id.Id cancellationToken
                    return course
                }
        
        member this.GetCourses (ids: CourseId[]) =
            result
                {
                    let!
                        courses =
                            ids
                            |> List.ofArray
                            |> List.traverseResultM (fun id -> this.GetCourse id )
                    return courses
                }

        member this.GetCoursesAsync (ids: CourseId[]) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    let!
                        courses =
                            ids
                            |> List.ofArray
                            |> List.traverseTaskResultM (fun id -> this.GetCourseAsync id cancellationToken)
                    return courses
                }
        
        member this.RenameStudent (id: StudentId, newName: string) =
            result
                {
                    let renameCommand = StudentCommands.Rename newName
                    let! result =
                        runAggregateCommand<StudentAggregate, StudentEvents, string>
                            id.Id
                            eventStore
                            messageSenders
                            renameCommand
                    
                    return result        
                }
                
        member this.DeleteStudent (studentId: StudentId) =
            result
                {
                    let! student = this.GetStudent studentId
                    let courseSubscribed = student.Courses
                    let unsubscriptionCommands: List<AggregateCommand<CourseAggregate, CourseEvents>> =
                        courseSubscribed
                        |> List.map (fun _ -> CourseCommands.UnenrollStudent studentId)
                   
                    let! result =
                        runDeleteAndNAggregateCommandsMd<StudentAggregate, StudentEvents, CourseAggregate, CourseEvents, string>
                            eventStore
                            messageSenders
                            ""
                            studentId.Id
                            (courseSubscribed |>> _.Id)
                            unsubscriptionCommands
                            (fun _ -> true)
                    
                    return result 
                }
        
        member this.RenameCourse (id: CourseId, newName: string) =
            result
                {
                    let renameCommand = CourseCommands.Rename newName
                    let! result =
                        runAggregateCommand<CourseAggregate, CourseEvents, string>
                            id.Id
                            eventStore
                            messageSenders
                            renameCommand
                    return result       
                }
            
        member this.EnrollStudentToCourse (studentId: StudentId) (courseId: CourseId) =
            result
                {
                    let addCourseToStudentEnrollments = StudentCommands.Enroll courseId
                    let addStudentToCourseEnrollments = CourseCommands.EnrollStudent studentId
                    return!
                        runTwoAggregateCommands
                            studentId.Id
                            courseId.Id
                            eventStore
                            messageSenders
                            addCourseToStudentEnrollments
                            addStudentToCourseEnrollments
                }

        member this.EnrollStudentToCourseAsync (studentId: StudentId) (courseId: CourseId) (cancellationToken: Option<CancellationToken>) =
            taskResult
                {
                    let addCourseToStudentEnrollments = StudentCommands.Enroll courseId
                    let addStudentToCourseEnrollments = CourseCommands.EnrollStudent studentId

                    return! 
                        runTwoNAggregateCommandsMdAsync 
                            [studentId.Id]
                            [courseId.Id]
                            eventStore 
                            messageSenders 
                            ""
                            [addCourseToStudentEnrollments]
                            [addStudentToCourseEnrollments]
                            cancellationToken
                }
