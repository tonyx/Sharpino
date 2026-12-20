namespace Sharpino.Sample._11.Infrastructure

open System.Text.Json
open Sharpino.Sample._11.Student
open Sharpino.Sample._11.Definitions

type StudentAggregate =
    | StudentAggregate of Student

    member this.Value = let (StudentAggregate student) = this in student
    static member Version = "_01"
    static member StorageName = "_student"
    member this.Id = this.Value.StudentId.Id

    static member Deserialize(x: string) =
        try
            JsonSerializer.Deserialize<Student> (x, jsonOptions)
            |> StudentAggregate
            |> Ok
        with
        | ex ->
            Error (ex.Message)

    member this.Serialize =
        JsonSerializer.Serialize (this.Value, jsonOptions)
