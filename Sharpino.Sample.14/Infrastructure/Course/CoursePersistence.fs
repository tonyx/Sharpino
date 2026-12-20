namespace Sharpino.Sample._14.Infrastructure

open System.Text.Json
open Sharpino.Sample._14.Course
open Sharpino.Sample._14.Definitions

type CourseAggregate =
    | CourseAggregate of Course

    member this.Value = let (CourseAggregate course) = this in course
    static member Version = "_01"
    static member StorageName = "_course"
    static member SnapshotsInterval = 15
    member this.Id = this.Value.CourseId.Id

    static member Deserialize(x: string): Result<CourseAggregate, string> =
        try
            JsonSerializer.Deserialize<Course> (x, jsonOptions)
            |> CourseAggregate
            |> Ok
        with
        | ex ->
            Error (ex.Message)

    member this.Serialize =
        JsonSerializer.Serialize(this.Value, jsonOptions)
