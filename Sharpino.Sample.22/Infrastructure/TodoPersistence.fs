namespace Sharpino.Template.Infrastructure

open System.Text.Json
open Sharpino.Template.Commons
open Sharpino.Template.Models

type TodoAggregate =
    | TodoAggregate of Todo

    member this.Value = let (TodoAggregate todo) = this in todo
    member this.Id = this.Value.TodoId.Value
    static member StorageName = "_Todo"
    static member Version = "_01"
    member this.Serialize =
        (this.Value, jsonOptions) |> JsonSerializer.Serialize
    static member Deserialize (data: string) =
        try
            JsonSerializer.Deserialize<Todo>(data, jsonOptions)
            |> TodoAggregate
            |> Ok
        with ex -> Error ex.Message
