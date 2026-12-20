namespace Sharpino.Sample._15

open System.Threading
open FsToolkit.ErrorHandling
open Sharpino
open Sharpino.Cache
open FSharpPlus.Operators
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.Storage
open Sharpino.Sample._15.Course
open Sharpino.Sample._15.CourseEvents
open Sharpino.Sample._15.Student
open Sharpino.Sample._15.StudentEvents
open Sharpino.Sample._15.Enrollment
open Sharpino.Sample._15.EnrollmentEvents
open Sharpino.Sample._15.EnrollmentCommands
open Sharpino.Sample._15.Commons.Definitions
open Sharpino.Sample._15.Details
open Sharpino.Sample._15.Infrastructure
open FsToolkit.ErrorHandling
open System

module CourseManager =
    type CourseManager
        (
            eventStore: IEventStore<string>,
            messageSenders: MessageSenders,
            courseViewer: AggregateViewer<CourseAggregate>,
            studentViewer: AggregateViewer<StudentAggregate>,
            enrollmentViewer: AggregateViewer<EnrollmentsAggregate>
        ) =

        member this.AddCourse (course: Course) =
            result
                {
                    return!
                        runInit<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (CourseAggregate course)
                }
        member this.AddCourseAsync (course: Course, ?ct: CancellationToken) =
            let ct = defaultArg ct CancellationToken.None
            taskResult
                {
                    return!
                        runInitAsync<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (CourseAggregate course)
                        (Some ct)
                }
        member this.AddCourses (courses: Course[]) =
            result
                {
                    return!
                        runMultipleInit<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (courses |> Array.map CourseAggregate)
                }
       
        member this.AddCoursesAsync (courses: Course[], ?ct: CancellationToken) =
            let ct = defaultArg ct CancellationToken.None
            taskResult
                {
                    return!
                        runMultipleInitAsync<CourseAggregate, CourseEvents, string>
                        eventStore
                        messageSenders
                        (courses |> Array.map CourseAggregate)
                        (Some ct)
                }

        member this.AddStudent (student: Student) =
            result
                {
                    return!
                        runInit<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (StudentAggregate student)
                }
        member this.AddStudentAsync (student: Student, ?ct: CancellationToken) =
            let ct = defaultArg ct CancellationToken.None
            taskResult
                {
                    return!
                        runInitAsync<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (StudentAggregate student)
                        (Some ct)
                }
        
        member this.RenameCourse (id: CourseId) (newName: String) =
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
        
        member private this.GetOrCreateEnrollments () =
            result {
                let existing = enrollmentViewer enrollmentId.Id
                match existing with
                | Ok (_, EnrollmentsAggregate enrollments) ->
                    return enrollments
                | Error _ ->
                    let newEnrollments = { EnrollmentId = enrollmentId; Enrollments = [] }
                    do! runInit<EnrollmentsAggregate, EnrollmentEvents, string>
                            eventStore
                            messageSenders
                            (EnrollmentsAggregate newEnrollments)
                    return newEnrollments
            }

        member this.GetCourses (studentId: StudentId) =
            result {
                let! enrollments = this.GetEnrollments studentId
                let! courses =
                    enrollments
                    |> List.map (fun e -> courseViewer e.CourseId.Id |> Result.map (snd >> fun (CourseAggregate c) -> c))
                    |> Result.sequence
                return courses
            }

        member this.GetStudentsEnrolledInACourse (courseId: CourseId) =
            result {
                let! enrollments = this.GetEnrollmentsForCourse courseId
                let! students =
                    enrollments
                    |> List.map (fun e -> studentViewer e.StudentId.Id |> Result.map (snd >> fun (StudentAggregate s) -> s))
                    |> Result.sequence
                return students
            }

        member this.GetEnrollmentsForCourse (courseId: CourseId) =
            result {
                let! enrollments = this.GetOrCreateEnrollments()
                let courseEnrollments =
                    enrollments.Enrollments
                    |> List.filter (fun e -> e.CourseId = courseId)
                return courseEnrollments
            }

        member this.GetEnrollments (studentId: StudentId) =
            result {
                let! enrollments = this.GetOrCreateEnrollments()
                let studentEnrollments =
                    enrollments.Enrollments
                    |> List.filter (fun e -> e.StudentId = studentId)
                return studentEnrollments
            }

        member this.GetEnrollments () =
            result {
                let! _, EnrollmentsAggregate enrollments = enrollmentViewer enrollmentId.Id
                return enrollments
            }
        
        member this.GetEphemeralDetails (studentId: StudentId) =
            result {
                let! (_, StudentAggregate student) = studentViewer studentId.Id
                let! courses = this.GetCourses studentId
                return { Student = student; EnrolledInCourses = courses }
            }
        
        member this.GetRefreshableDetails (studentId: StudentId) =
            let detailsBuilder =
                fun () ->
                    let refresher =
                        fun () ->
                            this.GetEphemeralDetails studentId
                    result
                        {
                            let! studentDetails = refresher ()
                            return
                                {
                                    StudentDetails = studentDetails
                                    Refresher =  refresher
                                } :> RefreshableAsync<_>
                                ,
                                studentId.Id :: Enrollment.enrollmentId.Id ::  (studentDetails.EnrolledInCourses |> Array.toList |>> _.CourseId.Id)
                        }
            let key = DetailsCacheKey.OfType typeof<RefreshableStudentDetails> studentId.Id
            StateView.getRefreshableDetails<RefreshableStudentDetails> detailsBuilder key

        member this.GetDetails (studentId: StudentId) =
            this.GetRefreshableDetails studentId
            |> Result.map (fun details -> details.StudentDetails)
            
        member this.CreateEnrollment (studentId: StudentId) (courseId: CourseId) =
            result {
                let! enrollments = this.GetOrCreateEnrollments()
                do! 
                    enrollments.Enrollments
                    |> List.exists (fun e -> e.StudentId = studentId && e.CourseId = courseId)
                    |> not
                    |> Result.ofBool "Student is already enrolled in this course."

                let enrollmentItem = 
                    { CourseId = courseId
                      StudentId = studentId
                      EnrollmentDate = DateTime.UtcNow }
                    
                let studentDetailsKey = DetailsCacheKey.OfType typeof<RefreshableStudentDetails> studentId.Id
                let _ =
                    DetailsCache.Instance.UpdateMultipleAggregateIdAssociation [|courseId.Id|] studentDetailsKey
                    
                let command = EnrollmentCommands.AddEnrollment enrollmentItem
                let! result = 
                    runAggregateCommand<EnrollmentsAggregate, EnrollmentEvents, string>
                        enrollmentId.Id
                        eventStore
                        messageSenders
                        command
                return result
            }
            
        member this.GetAllEnrollmentEvents () =
            taskResult {
                let! enrollmentEvents = StateView.getFilteredAggregateEventsInATimeIntervalAsync<EnrollmentsAggregate, EnrollmentEvents, string> Enrollment.enrollmentId.Id eventStore DateTime.MinValue DateTime.MaxValue (fun _ -> true) None
                return enrollmentEvents
            }    
        member this.GetAllEnrollmentEvents2 () =
            taskResult {
                let! enrollmentEvents = StateView.getFilteredMultipleAggregateEventsInATimeIntervalAsync<EnrollmentsAggregate, EnrollmentEvents, string> [Enrollment.enrollmentId.Id] eventStore DateTime.MinValue DateTime.MaxValue (fun _ -> true) None
                return enrollmentEvents
            }
        
        member this.GetAllEnrollmentEvents3 () =
            taskResult {
                let! events = StateView.GetAllAggregateEventsInATimeIntervalAsync<EnrollmentsAggregate, EnrollmentEvents, string> eventStore DateTime.MinValue DateTime.MaxValue None
                return events
            }    
