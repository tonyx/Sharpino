namespace Sharpino.Sample._11
open Sharpino.Sample._11.Course
open Sharpino.Sample._11.Infrastructure
open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open System.Text.Json
open System.Text.Json.Serialization
open Sharpino.Sample._11.Definitions

module CourseEvents =
    type CourseEvents =
        | Enrolled of StudentId
        | Unenrolled of StudentId
        | CourseNoOp
        interface Event<CourseAggregate> with
            member this.Process (CourseAggregate course) =
                match this with
                | Enrolled id -> course.Enroll id |> Result.map CourseAggregate
                | Unenrolled id -> course.Unenroll id |> Result.map CourseAggregate
                | CourseNoOp -> Ok (CourseAggregate course)
       
        static member Deserialize (x: string): Result<CourseEvents, string> =
            try
                JsonSerializer.Deserialize<CourseEvents> (x, jsonOptions) |> Ok
            with
            | ex ->
                Error (ex.Message)
        member this.Serialize =
            JsonSerializer.Serialize (this, jsonOptions)
