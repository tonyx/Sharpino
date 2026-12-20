
namespace Sharpino.Template.Models

open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.Core
open System.Text.Json
open FsToolkit.ErrorHandling
open System

type UserEvents =
    | Renamed of string
    | TodoAssigned of TodoId
    | TodoDetatched of TodoId
    | UserNoOp
    
    interface Event<UserAggregate> with
        member this.Process (UserAggregate user) =
            match this with
            | Renamed newName -> user.Rename newName |> Result.map UserAggregate
            | TodoAssigned todoId -> user.AssignTodo todoId |> Result.map UserAggregate
            | TodoDetatched todoId -> user.DetatchTodo todoId |> Result.map UserAggregate
            | UserNoOp -> Ok (UserAggregate user)

    static member Deserialize (x: string): Result<UserEvents, string> =
        try
            JsonSerializer.Deserialize<UserEvents> (x, jsonOptions) |> Ok
        with
            | ex -> Error ex.Message
        
    member this.Serialize =
        JsonSerializer.Serialize (this, jsonOptions)
