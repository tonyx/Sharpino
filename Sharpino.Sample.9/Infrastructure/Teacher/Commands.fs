namespace Sharpino.Sample._9

open FSharpPlus
open FsToolkit.ErrorHandling
open System

open Sharpino.Core
open Sharpino.Sample._9.Teacher
open Sharpino.Sample._9.TeacherEvents
open Sharpino.Sample._9.Infrastructure

module TeacherCommands =
    type TeacherCommands =
        | AddCourse of Guid
        | RemoveCourse of Guid
        interface AggregateCommand<TeacherAggregate, TeacherEvents> with
            member this.Execute (TeacherAggregate x) = 
                match this with
                | AddCourse id ->
                    x.AddCourse id
                    |> Result.map (fun i -> (TeacherAggregate i, [CourseAdded id]))
                | RemoveCourse id ->
                    x.RemoveCourse id
                    |> Result.map (fun i -> (TeacherAggregate i, [CourseRemoved id]))
            member this.Undoer =
                None
