namespace Tonyx.Sharpino.Pub
open Tonyx.Sharpino.Pub.Commons
open Tonyx.Sharpino.Pub.Infrastructure
open Sharpino.Definitions
open Sharpino.Core
open Sharpino.Utils
open Tonyx.Sharpino.Pub.Supplier

type SupplierEvents =
    | PhoneChanged of string
    | EmailChanged of string
    | SupplierNoOp
        interface Event<SupplierAggregate> with
            member this.Process (SupplierAggregate supplier) =
                match this with
                | PhoneChanged phone ->
                    supplier.ChangePhone phone |> Result.map SupplierAggregate
                | EmailChanged email ->
                    supplier.ChangeEmail email |> Result.map SupplierAggregate
                | SupplierNoOp -> Ok (SupplierAggregate supplier)
    static member Deserialize x =
        serializer.Deserialize<SupplierEvents> x    
    member this.Serialize =
        this
        |> serializer.Serialize
