namespace ShoppingCart

open Sharpino.Commons
open ShoppingCart.Cart
open ShoppingCart.Infrastructure
open System
open Sharpino.Core

module CartEvents =
    type CartEvents =
    | GoodAdded of Guid * int
    | GoodRemoved of Guid
    | GoodsAdded of (Guid * int) list
    | CartNoOp
        interface Event<CartAggregate> with
            member this.Process (CartAggregate cart) =
                match this with
                | GoodAdded (goodRef, quantity) -> cart.AddGood (goodRef, quantity) |> Result.map CartAggregate
                | GoodRemoved goodRef -> cart.RemoveGood goodRef |> Result.map CartAggregate
                | GoodsAdded goodsList -> cart.AddGoods goodsList |> Result.map CartAggregate
                | CartNoOp -> Ok (CartAggregate cart)

        static member Deserialize json =
            jsonPSerializer.Deserialize<CartEvents> json

        member this.Serialize =
            jsonPSerializer.Serialize this
