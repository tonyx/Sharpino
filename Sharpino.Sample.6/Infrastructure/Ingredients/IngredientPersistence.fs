namespace Tonyx.Sharpino.Pub.Infrastructure

open Tonyx.Sharpino.Pub
open Tonyx.Sharpino.Pub.Commons

type IngredientAggregate =
    | IngredientAggregate of Ingredient

    member this.Value = let (IngredientAggregate ingredient) = this in ingredient
    member this.Id = this.Value.Id
    member this.Serialize =
        this.Value
        |> serializer.Serialize
    static member Deserialize json =
        serializer.Deserialize<Ingredient> json
        |> Result.map IngredientAggregate
    static member StorageName =
        "_ingredient"
    static member Version =
        "_01"
