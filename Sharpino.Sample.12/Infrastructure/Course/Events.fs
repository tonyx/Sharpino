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
        | StudentAdded of Guid
        | StudentRemoved of Guid
        | CourseNoOp
        interface Event<CourseAggregate> with
            member this.Process (CourseAggregate course) =
                match this with
                | StudentAdded id -> course.AddStudent id |> Result.map CourseAggregate
                | StudentRemoved id -> course.RemoveStudent id |> Result.map CourseAggregate
                | CourseNoOp -> Ok (CourseAggregate course)
       
        static member Deserialize (x: byte[]): Result<CourseEvents, string> =
            binarySerializer.Deserialize<CourseEvents> x
        member this.Serialize =
            binarySerializer.Serialize this
