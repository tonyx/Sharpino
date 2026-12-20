namespace ShoppingCartBinary.Infrastructure

open Sharpino.Commons
open ShoppingCartBinary.Good

type GoodAggregate =
    | GoodAggregate of Good

    member this.Value = let (GoodAggregate good) = this in good
    member this.Id = this.Value.Id
    static member StorageName = "_good"
    static member Version = "_01"
    static member Deserialize x =
        binarySerializer.Deserialize<Good> x
        |> Result.map GoodAggregate
    member this.Serialize =
        binarySerializer.Serialize this.Value
