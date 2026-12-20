namespace ShoppingCartBinary.Infrastructure

open Sharpino.Commons
open ShoppingCartBinary.Cart

type CartAggregate =
    | CartAggregate of Cart

    member this.Value = let (CartAggregate cart) = this in cart
    member this.Id = this.Value.Id
    static member StorageName = "_cart"
    static member Version = "_01"
    static member Deserialize x =
        binarySerializer.Deserialize<Cart> x
        |> Result.map CartAggregate
    member this.Serialize =
        binarySerializer.Serialize this.Value
