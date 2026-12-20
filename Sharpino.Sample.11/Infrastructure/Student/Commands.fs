namespace Sharpino.Sample._11

open Sharpino.Sample._11.Definitions
open Sharpino.Sample._11.Student
open Sharpino.Sample._11.StudentEvents
open Sharpino.Sample._11.Infrastructure

open System
open Sharpino.Core
module StudentCommands =
    type StudentCommands =
        | Enroll of CourseId
        | Unenroll of CourseId
        interface AggregateCommand<StudentAggregate, StudentEvents> with
            member this.Execute (StudentAggregate student) =
                match this with
                | Enroll id ->
                    student.EnrollCourse id
                    |> Result.map (fun i -> (StudentAggregate i, [ EnrolledCourse id ]))
                | Unenroll id ->
                    student.UnenrollCourse id
                    |> Result.map (fun i -> (StudentAggregate i, [ UnenrolledCourse id ]))
            member this.Undoer =
                None
