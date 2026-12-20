namespace Sharpino.Sample._9.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._9.Balance

type BalanceAggregate =
    | BalanceAggregate of Balance

    member this.Value = let (BalanceAggregate balance) = this in balance
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_balance"

    static member Deserialize (json: string) =
        jsonPSerializer.Deserialize<Balance> json
        |> Result.map BalanceAggregate
    member this.Serialize =
        jsonPSerializer.Serialize this.Value
