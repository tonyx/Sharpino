namespace Tonyx.Sharpino.Pub.Infrastructure

open Tonyx.Sharpino.Pub
open Tonyx.Sharpino.Pub.Commons

type DishAggregate =
    | DishAggregate of Dish

    member this.Value = let (DishAggregate dish) = this in dish
    member this.Id = this.Value.Id
    static member StorageName =
        "_dish"
    static member Version =
        "_01"
    member this.Serialize =
        this.Value
        |> serializer.Serialize
    static member Deserialize json =
        serializer.Deserialize<Dish> json
        |> Result.map DishAggregate
