namespace ShoppingCart
open Sharpino.Commons
open System
open Sharpino.Core

open ShoppingCart.GoodsContainer
open ShoppingCart.Infrastructure

module GoodsContainerEvents =
    type GoodsContainerEvents =
        | GoodAdded of Guid
        | GoodRemoved of Guid
        | CartAdded of Guid
        | GoodsContainerNoOp
            interface Event<GoodsContainerContext> with
                member this.Process (GoodsContainerContext goodsContainer) =
                    match this with
                    | GoodAdded goodRef -> goodsContainer.AddGood goodRef |> Result.map GoodsContainerContext
                    | GoodRemoved goodRef -> goodsContainer.RemoveGood goodRef |> Result.map GoodsContainerContext
                    | CartAdded cartRef -> goodsContainer.AddCart cartRef |> Result.map GoodsContainerContext
                    | GoodsContainerNoOp -> Ok (GoodsContainerContext goodsContainer)

        static member Deserialize x =
            jsonPSerializer.Deserialize<GoodsContainerEvents> x
        member this.Serialize =
            jsonPSerializer.Serialize this
