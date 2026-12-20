namespace Sharpino.Sample._14
open Sharpino.Sample._14.Course
open Sharpino.Sample._14.Infrastructure
open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open System.Text.Json
open System.Text.Json.Serialization
open Sharpino.Sample._14.Definitions

module CourseEvents =
    type CourseEvents =
        | StudentEnrolled of StudentId
        | StudentUnenrolled of StudentId
        | Renamed of string
        | CourseNoOp
        interface Event<CourseAggregate> with
            member this.Process (CourseAggregate course) =
                match this with
                | StudentEnrolled studentId -> course.EnrollStudent studentId |> Result.map CourseAggregate
                | StudentUnenrolled studentId -> course.UnenrollStudent studentId |> Result.map CourseAggregate
                | Renamed name -> course.Rename name |> Result.map CourseAggregate
                | CourseNoOp -> Ok (CourseAggregate course)
       
        static member Deserialize (x: string): Result<CourseEvents, string> =
            try
                JsonSerializer.Deserialize<CourseEvents> (x, jsonOptions) |> Ok
            with
            | ex ->
                Error (ex.Message)
        member this.Serialize =
            JsonSerializer.Serialize (this, jsonOptions)
