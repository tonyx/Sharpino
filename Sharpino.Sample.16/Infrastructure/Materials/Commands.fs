namespace Sharpino.Template.Models
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.Core
open System.Text.Json
open FsToolkit.ErrorHandling
open sharpino.Template.Models

type MaterialCommands =
    | Consume of Quantity
    | Add of Quantity
    interface AggregateCommand<MaterialAggregate, MaterialEvents> with
        member this.Execute (MaterialAggregate state) =
            match this with
            | Consume quantity ->
                state.Consume quantity
                |> Result.map (fun s -> MaterialAggregate s, [Consumed quantity])
            | Add quantity ->
                state.Add quantity
                |> Result.map (fun s -> MaterialAggregate s, [Added quantity])
        member this.Undoer =
            None
