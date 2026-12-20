namespace ShoppingCartBinary
open ShoppingCartBinary.GoodsContainer
open ShoppingCartBinary.Infrastructure
open Sharpino.Commons
open System
open Sharpino.Core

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
            binarySerializer.Deserialize<GoodsContainerEvents> x
        member this.Serialize =
            binarySerializer.Serialize this
