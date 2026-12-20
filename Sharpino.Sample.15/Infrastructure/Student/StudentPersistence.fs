namespace Sharpino.Sample._15.Infrastructure

open System.Text.Json
open Sharpino
open Sharpino.Sample._15.Commons.Definitions
open Sharpino.Sample._15.Student

type StudentAggregate =
    | StudentAggregate of Student

    member this.Value = let (StudentAggregate student) = this in student
    member this.Id = this.Value.StudentId.Id
    static member Version = "_01"
    static member StorageName = "_Student"

    static member Deserialize (x: string): Result<StudentAggregate, string> =
        try
            JsonSerializer.Deserialize<Student> (x, jsonOptions)
            |> StudentAggregate
            |> Ok
        with
            | ex -> Error ex.Message

    member this.Serialize =
        JsonSerializer.Serialize (this.Value, jsonOptions)
