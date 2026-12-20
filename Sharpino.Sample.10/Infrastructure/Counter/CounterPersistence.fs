namespace Sharpino.Sample._10.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._10.Models.Counter

type CounterAggregate =
    | CounterAggregate of Counter

    member this.Value = let (CounterAggregate counter) = this in counter
    member this.Id = this.Value.Id
    member this.Serialize =
        binarySerializer.Serialize this.Value
    static member Deserialize x =
        binarySerializer.Deserialize<Counter> x
        |> Result.map CounterAggregate
    static member StorageName = "_counter"
    static member Version = "_01"
