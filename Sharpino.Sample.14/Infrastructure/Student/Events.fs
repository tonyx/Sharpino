namespace Sharpino.Sample._14

open Sharpino.Sample._14.Student
open Sharpino.Sample._14.Infrastructure
open Sharpino.Commons
open Sharpino.Core

open Sharpino.Sample._14.Definitions
open System.Text.Json

module StudentEvents =
    type StudentEvents =
        | EnrolledCourse of CourseId
        | UnenrolledCourse of CourseId
        | Renamed of string
        | StudentNoOp
        interface Event<StudentAggregate> with
            member this.Process (StudentAggregate student) =
                match this with
                | EnrolledCourse id -> student.EnrollCourse id |> Result.map StudentAggregate
                | UnenrolledCourse id -> student.UnenrollCourse id |> Result.map StudentAggregate
                | Renamed name -> student.Rename name |> Result.map StudentAggregate
                | StudentNoOp -> Ok (StudentAggregate student)
       
        static member Deserialize (x: string) =
            try
                JsonSerializer.Deserialize<StudentEvents> (x, jsonOptions) |> Ok
            with
            | ex ->
                Error (ex.Message)
                
        member this.Serialize =
            JsonSerializer.Serialize (this, jsonOptions)
