namespace Sharpino.Sample._9

open Sharpino.Sample._9.Course
open Sharpino.Sample._9.CourseEvents
open Sharpino.Sample._9.Infrastructure
open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino

module CourseCommands =
    type CourseCommands =
        | AddStudent of Guid
        | RemoveStudent of Guid
        | AddTeacher of Guid 
        interface AggregateCommand<CourseAggregate, CourseEvents> with
            member this.Execute (CourseAggregate course) =
                match this with
                | AddStudent id ->
                    course.AddStudent id
                    |> Result.map (fun i -> (CourseAggregate i, [StudentAdded id]))
                | RemoveStudent id ->
                    course.RemoveStudent id
                    |> Result.map (fun i -> (CourseAggregate i, [StudentRemoved id]))
                | AddTeacher id ->
                    course.AddTeacher id
                    |> Result.map (fun i -> (CourseAggregate i, [TeacherAdded id]))
            member this.Undoer =
                None
