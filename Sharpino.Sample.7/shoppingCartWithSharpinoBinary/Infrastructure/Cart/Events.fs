namespace ShoppingCartBinary

open ShoppingCartBinary.Cart
open ShoppingCartBinary.Infrastructure
open System
open Sharpino.Commons
open Sharpino.Core
module CartEvents =
    type CartEvents =
    | GoodAdded of Guid * int
    | GoodRemoved of Guid
    | GoodsAdded of List<(Guid * int)>
    | CartNoOp
        interface Event<CartAggregate> with
            member this.Process (CartAggregate cart) =
                match this with
                | GoodAdded (goodRef, quantity) -> cart.AddGood (goodRef, quantity) |> Result.map CartAggregate
                | GoodRemoved goodRef -> cart.RemoveGood goodRef |> Result.map CartAggregate
                | GoodsAdded goodsList -> cart.AddGoods goodsList |> Result.map CartAggregate
                | CartNoOp -> Ok (CartAggregate cart)

        static member Deserialize x =
            binarySerializer.Deserialize<CartEvents> x

        member this.Serialize =
            binarySerializer.Serialize this
