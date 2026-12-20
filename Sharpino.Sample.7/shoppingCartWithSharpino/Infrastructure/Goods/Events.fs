namespace ShoppingCart

open Sharpino.Core
open Sharpino.Commons
open ShoppingCart.Good
open ShoppingCart.Infrastructure

module GoodEvents =
    type GoodEvents =
    | PriceChanged of decimal
    | QuantityAdded of int
    | QuantityRemoved of int
    | GoodNoOp
     
        interface Event<GoodAggregate> with
            member this.Process (GoodAggregate good) =
                match this with
                | PriceChanged price -> good.SetPrice price |> Result.map GoodAggregate
                | QuantityAdded quantity -> good.AddQuantity quantity |> Result.map GoodAggregate
                | QuantityRemoved quantity -> good.RemoveQuantity quantity |> Result.map GoodAggregate
                | GoodNoOp -> Ok (GoodAggregate good)

        static member Deserialize json =
            jsonPSerializer.Deserialize<GoodEvents> json

        member this.Serialize =
            jsonPSerializer.Serialize this
