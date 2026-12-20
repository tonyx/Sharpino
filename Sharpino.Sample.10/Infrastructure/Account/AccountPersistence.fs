namespace Sharpino.Sample._10.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._10.Models.Account

type AccountAggregate =
    | AccountAggregate of Account

    member this.Value = let (AccountAggregate account) = this in account
    member this.Id = this.Value.Id
    member this.Serialize =
        binarySerializer.Serialize this.Value
    static member Deserialize x =
        binarySerializer.Deserialize<Account> x
        |> Result.map AccountAggregate
    static member StorageName = "_account"
    static member Version = "_01"
