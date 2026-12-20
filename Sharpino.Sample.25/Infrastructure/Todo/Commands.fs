
namespace Sharpino.Template.Models
open Sharpino.Template.Models
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.Core
open System.Text.Json
open FsToolkit.ErrorHandling
open System

type TodoCommands =
    | Activate of DateTime
    | Complete of DateTime
    | UpdatePrivateData of string
    interface AggregateCommand<TodoAggregate, TodoEvents> with
        member this.Execute (TodoAggregate todo) =
            match this with
            | Activate dateTime -> 
                todo.Activate dateTime
                |> Result.map (fun s -> (TodoAggregate s, [Activated  dateTime]))

            | Complete dateTime -> 
                todo.Complete dateTime
                |> Result.map (fun s -> (TodoAggregate s, [Completed  dateTime]))

            | UpdatePrivateData privateData -> 
                todo.UpdatePrivateData privateData
                |> Result.map (fun s -> (TodoAggregate s, [PrivateDataUpdated  privateData]))
        
        member this.Undoer =
            None
