
namespace Sharpino.Template.Models
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.Core
open System.Text.Json
open FsToolkit.ErrorHandling
open System

type TodoEvents =
    | Activated of DateTime
    | Completed of DateTime
    | PrivateDataUpdated of string
    | TodoNoOp
    interface Event<TodoAggregate> with
        member this.Process (TodoAggregate todo) =
            match this with
            | Activated dateTime -> todo.Activate dateTime |> Result.map TodoAggregate
            | Completed dateTime -> todo.Complete dateTime |> Result.map TodoAggregate
            | PrivateDataUpdated privateData -> todo.UpdatePrivateData privateData |> Result.map TodoAggregate
            | TodoNoOp -> Ok (TodoAggregate todo)

    static member Deserialize (x: string): Result<TodoEvents, string> =
        try
            JsonSerializer.Deserialize<TodoEvents> (x, jsonOptions) |> Ok
        with
            | ex -> Error ex.Message
        
    member this.Serialize =
        JsonSerializer.Serialize (this, jsonOptions)




