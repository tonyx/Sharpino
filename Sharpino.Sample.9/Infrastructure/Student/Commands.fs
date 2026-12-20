namespace Sharpino.Sample._9

open Sharpino.Sample._9.Student
open Sharpino.Sample._9.StudentEvents
open Sharpino.Sample._9.Infrastructure

open System
open Sharpino.Core

module StudentCommands =
    type StudentCommands =
        | AddCourse of Guid
        | RemoveCourse of Guid
        interface AggregateCommand<StudentAggregate, StudentEvents> with
            member this.Execute (StudentAggregate student) =
                match this with
                | AddCourse id ->
                    student.AddCourse id
                    |> Result.map (fun i -> (StudentAggregate i, [CourseAdded id]))
                | RemoveCourse id ->
                    student.RemoveCourse id
                    |> Result.map (fun i -> (StudentAggregate i, [CourseRemoved id]))
            member this.Undoer =
                None
