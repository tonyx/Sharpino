namespace Tonyx.Sharpino.Pub
open FSharpPlus
open FsToolkit.ErrorHandling
open Sharpino.Definitions
open Sharpino.Utils
open Sharpino.Core
open Tonyx.Sharpino.Pub.Infrastructure
open System


module IngredientCommands =
    type IngredientCommands =
        | AddIngredientType of IngredientType
        | RemoveIngredientType of IngredientType
        | AddMeasureType of MeasureType
        | RemoveMeasureType of MeasureType
            interface AggregateCommand<IngredientAggregate, IngredientEvents> with
                member this.Execute (IngredientAggregate x) =
                    match this with
                    | AddIngredientType t ->
                        x.AddIngredientType t
                        |> Result.map (fun x -> (IngredientAggregate x, [IngredientEvents.AddIngredientType t]))
                    | RemoveIngredientType t ->
                        x.RemoveIngredientType t
                        |> Result.map (fun x -> (IngredientAggregate x, [IngredientEvents.RemoveIngredientType t]))
                    | AddMeasureType t ->
                        x.AddMeasureType t
                        |> Result.map (fun x -> (IngredientAggregate x, [IngredientEvents.AddMeasureType t]))
                    | RemoveMeasureType t ->
                        x.RemoveMeasureType t
                        |> Result.map (fun x -> (IngredientAggregate x, [IngredientEvents.RemoveMeasureType t]))
                member this.Undoer = None
