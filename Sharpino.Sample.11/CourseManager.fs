namespace Sharpino.Sample._11

open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Microsoft.Extensions.Logging
open Sharpino.CommandHandler
open Sharpino.Core

open Sharpino.EventBroker
open Sharpino.Sample._11.Course
open Sharpino.Sample._11.CourseEvents
open Sharpino.Sample._11.CourseCommands
open Sharpino.Sample._11.Definitions
open Sharpino.Sample._11.Student
open Sharpino.Sample._11.StudentEvents
open Sharpino.Sample._11.StudentCommands
open Sharpino.Sample._11.Infrastructure
open Sharpino.Storage
open Sharpino
open System

module CourseManager =
    type CourseManager
        (
            eventStore: IEventStore<string>,
            courseViewer: AggregateViewer<CourseAggregate>,
            studentViewer: AggregateViewer<StudentAggregate>,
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
        
        member this.AddMultipleStudents (students: Student[]) =
            result
                {
                    return!
                        runMultipleInit<StudentAggregate, StudentEvents, string>
                        eventStore
                        messageSenders
                        (students |> Array.map StudentAggregate)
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
        
        member this.GetStudent (id: StudentId)  =
            result
                {
                    let! _, StudentAggregate student = studentViewer id.Id
                    return student
                }
        
        member this.GetStudents (ids: List<StudentId>) =
            result
                {
                    let!
                        students =
                            ids
                            |> List.traverseResultM (fun id -> studentViewer id.Id |> Result.map (snd >> fun (StudentAggregate s) -> s))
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
        
        member this.GetCourse (id: CourseId) =
            result
                {
                    let! _, CourseAggregate course = courseViewer id.Id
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
        
        member this.EnrollStudentToCourse (studentId: StudentId) (courseId: CourseId) =
            result
                {
                    let addCourseToStudent = StudentCommands.Enroll courseId
                    let addStudentToCourse = CourseCommands.Enroll studentId
                    return!
                        runTwoAggregateCommands studentId.Id courseId.Id eventStore messageSenders addCourseToStudent addStudentToCourse
                }
                