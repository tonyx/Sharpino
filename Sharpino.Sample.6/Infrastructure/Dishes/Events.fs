namespace Tonyx.Sharpino.Pub
open Tonyx.Sharpino.Pub.Commons
open Tonyx.Sharpino.Pub.Infrastructure
open FSharpPlus
open FsToolkit.ErrorHandling
open Sharpino.Definitions
open Sharpino.Utils
open Sharpino.Core
open System

type DishEvents =
    | IngredientAdded of Guid
    | IngredientRemoved of Guid
    | DishNoOp

        interface Event<DishAggregate> with
            member this.Process (DishAggregate x) =
                match this with
                | IngredientAdded id ->
                    x.AddIngredient id |> Result.map DishAggregate
                | IngredientRemoved id ->
                    x.RemoveIngredient id |> Result.map DishAggregate
                | DishNoOp -> Ok (DishAggregate x)
    static member Deserialize x =
        serializer.Deserialize<DishEvents> x    
    member this.Serialize =
        this
        |> serializer.Serialize
