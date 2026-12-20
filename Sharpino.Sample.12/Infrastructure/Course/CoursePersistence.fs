namespace Sharpino.Sample._11.Infrastructure

open System
open Sharpino.Commons
open Sharpino.Sample._11.Course

type CourseAggregate =
    | CourseAggregate of Course

    member this.Value = let (CourseAggregate course) = this in course
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_course"

    static member Deserialize(x: byte[]): Result<CourseAggregate, string> =
        binarySerializer.Deserialize<Course> x
        |> Result.map CourseAggregate

    member this.Serialize =
        binarySerializer.Serialize this.Value
