namespace Tonyx.Sharpino.Pub
open FSharpPlus
open FsToolkit.ErrorHandling
open Sharpino.Definitions
open Sharpino.Utils
open Sharpino.Core
open Tonyx.Sharpino.Pub.Infrastructure
open System

type DishCommands =
    | AddIngredient of Guid
    | RemoveIngredient of Guid
        interface AggregateCommand<DishAggregate, DishEvents> with
            member this.Execute (DishAggregate x) =
                match this with
                | AddIngredient id ->
                    x.AddIngredient id
                    |> Result.map (fun s -> (DishAggregate s, [DishEvents.IngredientAdded id]))
                | RemoveIngredient id ->
                    x.RemoveIngredient id 
                    |> Result.map (fun s -> (DishAggregate s, [DishEvents.IngredientRemoved id]))
            member this.Undoer = None
