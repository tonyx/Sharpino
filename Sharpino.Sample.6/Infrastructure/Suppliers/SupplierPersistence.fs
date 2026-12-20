namespace Tonyx.Sharpino.Pub.Infrastructure

open Tonyx.Sharpino.Pub.Commons
open Tonyx.Sharpino.Pub.Supplier

type SupplierAggregate =
    | SupplierAggregate of Supplier

    member this.Value = let (SupplierAggregate supplier) = this in supplier
    member this.Id = this.Value.Id
    static member Deserialize json =
        serializer.Deserialize<Supplier> json
        |> Result.map SupplierAggregate
    static member StorageName =
        "_supplier"
    static member Version =
        "_01"
    member this.Serialize =
        serializer.Serialize this.Value
