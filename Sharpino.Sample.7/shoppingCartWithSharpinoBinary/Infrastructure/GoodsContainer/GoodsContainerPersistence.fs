namespace ShoppingCartBinary.Infrastructure

open Sharpino.Commons
open ShoppingCartBinary.GoodsContainer

type GoodsContainerContext =
    | GoodsContainerContext of GoodsContainer

    member this.Value = let (GoodsContainerContext gc) = this in gc
    static member Zero = GoodsContainerContext { GoodRefs = []; CartRefs = [] }
    static member StorageName = "_goodsContainer"
    static member Version = "_01"
    static member SnapshotsInterval = 15
    static member Deserialize x =
        binarySerializer.Deserialize<GoodsContainer> x
        |> Result.map GoodsContainerContext
    member this.Serialize =
        this.Value |> binarySerializer.Serialize
