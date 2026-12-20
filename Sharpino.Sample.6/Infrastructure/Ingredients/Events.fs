namespace Tonyx.Sharpino.Pub
open FSharpPlus
open FsToolkit.ErrorHandling
open Tonyx.Sharpino.Pub.Commons
open Tonyx.Sharpino.Pub.Infrastructure
open Sharpino.Definitions
open Sharpino.Utils
open Sharpino.Core
open System

type IngredientEvents =
    | AddIngredientType of IngredientType
    | RemoveIngredientType of IngredientType
    | AddMeasureType of MeasureType
    | RemoveMeasureType of MeasureType
    | IngredientNoOp
        interface Event<IngredientAggregate> with
            member this.Process (IngredientAggregate x) =
                match this with
                | AddIngredientType t ->
                    x.AddIngredientType t |> Result.map IngredientAggregate
                | RemoveIngredientType t ->
                    x.RemoveIngredientType t |> Result.map IngredientAggregate
                | RemoveMeasureType t ->
                    x.RemoveMeasureType t |> Result.map IngredientAggregate
                | AddMeasureType t ->
                    x.AddMeasureType t |> Result.map IngredientAggregate
                | IngredientNoOp -> Ok (IngredientAggregate x)
    static member Deserialize json =
        serializer.Deserialize<IngredientEvents> json
    member this.Serialize =
        this
        |> serializer.Serialize
