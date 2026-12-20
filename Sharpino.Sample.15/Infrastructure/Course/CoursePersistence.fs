namespace Sharpino.Sample._15.Infrastructure

open System.Text.Json
open Sharpino
open Sharpino.Sample._15.Commons.Definitions
open Sharpino.Sample._15.Course

type CourseAggregate =
    | CourseAggregate of Course

    member this.Value = let (CourseAggregate course) = this in course
    member this.Id = this.Value.CourseId.Id
    static member Version = "_01"
    static member StorageName = "_Course"

    static member Deserialize (x: string): Result<CourseAggregate, string> =
        try
            JsonSerializer.Deserialize<Course> (x, jsonOptions)
            |> CourseAggregate
            |> Ok
        with
            | ex -> Error ex.Message

    member this.Serialize =
        JsonSerializer.Serialize (this.Value, jsonOptions)
