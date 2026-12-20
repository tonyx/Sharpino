namespace ShoppingCart.Infrastructure

open Sharpino.Commons
open ShoppingCart.Cart

type CartAggregate =
    | CartAggregate of Cart

    member this.Value = let (CartAggregate cart) = this in cart
    member this.Id = this.Value.Id
    static member StorageName = "_cart"
    static member Version = "_01"
    static member SnapshotsInterval = 15
    static member Deserialize x =
        jsonPSerializer.Deserialize<Cart> x
        |> Result.map CartAggregate
    member this.Serialize =
        jsonPSerializer.Serialize this.Value
