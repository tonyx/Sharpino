namespace Sharpino.Sample._11.Infrastructure

open System.Text.Json
open Sharpino.Sample._11.Student2
open Sharpino.Sample._11.Definitions

type Student2Aggregate =
    | Student2Aggregate of Student2

    member this.Value = let (Student2Aggregate student) = this in student
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_student2"

    static member Deserialize(x: string) =
        try
            JsonSerializer.Deserialize<Student2> (x, jsonOptions)
            |> Student2Aggregate
            |> Ok
        with
        | ex ->
            Error (ex.Message)

    member this.Serialize =
        JsonSerializer.Serialize (this.Value, jsonOptions)
