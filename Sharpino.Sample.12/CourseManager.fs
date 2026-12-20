namespace Sharpino.Sample._11

open FsToolkit.ErrorHandling
open Sharpino.CommandHandler
open Sharpino.Core

open Sharpino.EventBroker
open Sharpino.Sample._11.Course
open Sharpino.Sample._11.CourseEvents
open Sharpino.Sample._11.CourseCommands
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
            eventStore: IEventStore<byte[]>,
            courseViewer: AggregateViewer<CourseAggregate>,
            studentViewer: AggregateViewer<StudentAggregate>,
            messageSenders: MessageSenders
        )
        =
        member this.AddStudent (student: Student) =
            result
                {
                    return!
                        runInit<StudentAggregate, StudentEvents, byte[]>
                        eventStore
                        messageSenders
                        (StudentAggregate student)
                }
        
        member this.AddMultipleStudents (students: Student[]) =
            result
                {
                    return!
                        runMultipleInit<StudentAggregate, StudentEvents, byte[]>
                        eventStore
                        messageSenders
                        (students |> Array.map StudentAggregate)
                }
        
        member this.GetStudent (id: Guid)  =
            result
                {
                    let! _, StudentAggregate student = studentViewer id
                    return student
                }
        
        member this.AddCourse (course: Course) =
            result
                {
                    return!
                        runInit<CourseAggregate, CourseEvents, byte[]>
                        eventStore
                        messageSenders
                        (CourseAggregate course)
                }
        
        member this.GetCourse (id: Guid) =
            result
                {
                    let! _, CourseAggregate course = courseViewer id
                    return course
                }
        member this.GetAllCourses () =
            result
                {
                    let! courses = StateView.getAllAggregateStates<CourseAggregate, CourseEvents, byte[]> eventStore
                    return courses |> List.map (fun (id, CourseAggregate c) -> (id, c))
                }
        member this.GetAllStudents () =
            result
                {
                    let! students = StateView.getAllAggregateStates<StudentAggregate, StudentEvents, byte[]> eventStore
                    return students |> List.map (fun (id, StudentAggregate s) -> (id, s))
                }
        member this.GetAllCoursesAsync () =
            taskResult
                {
                    let! courses = StateView.getAllAggregateStatesAsync<CourseAggregate, CourseEvents, byte[]> eventStore None
                    return courses |> List.map (fun (id, CourseAggregate c) -> (id, c))
                }
        member this.GetAllStudentsAsync () =
            taskResult
                {
                    let! students = StateView.getAllAggregateStatesAsync<StudentAggregate, StudentEvents, byte[]> eventStore None
                    return students |> List.map (fun (id, StudentAggregate s) -> (id, s))
                }
        
        member this.GetAllStudentsEnumerableAsync () =
            StateView.getAllAggregateStatesEnumerableAsync<StudentAggregate, StudentEvents, byte[]> eventStore None
        
        member this.GetStudentsFilteredEnumerableAsync (predicate: Student -> bool) =
            StateView.getAllFilteredAggregateStatesEnumerableAsync<StudentAggregate, StudentEvents, byte[]> (fun (StudentAggregate s) -> predicate s) eventStore None
        
        
        member this.GetCoursesFilteredAsync (predicate: Course -> bool) =
            taskResult
                {
                    let! courses = StateView.getAllFilteredAggregateStatesAsync<CourseAggregate, CourseEvents, byte[]> (fun (CourseAggregate c) -> predicate c) eventStore None
                    return courses |> List.map (fun (id, CourseAggregate c) -> (id, c))
                }
        
        member this.GetStudentsFilteredAsync (predicate: Student -> bool) =
            taskResult
                {
                    let! students = StateView.getAllFilteredAggregateStatesAsync<StudentAggregate, StudentEvents, byte[]> (fun (StudentAggregate s) -> predicate s) eventStore None
                    return students |> List.map (fun (id, StudentAggregate s) -> (id, s))
                }
        
        member this.SubscribeStudentToCourse (studentId: Guid) (courseId: Guid) =
            result
                {
                    let addCourseToStudent = StudentCommands.AddCourse courseId
                    let addStudentToCourse = CourseCommands.AddStudent studentId
                    return!
                        runTwoAggregateCommands studentId courseId eventStore messageSenders addCourseToStudent addStudentToCourse
                }
                