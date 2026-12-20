namespace Sharpino.Sample._9.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._9.Item

type ItemAggregate =
    | ItemAggregate of Item

    member this.Value = let (ItemAggregate item) = this in item
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_item"
    member this.Serialize =
        this.Value
        |> jsonPSerializer.Serialize
    static member Deserialize (json: string) =
        jsonPSerializer.Deserialize<Item> json
        |> Result.map ItemAggregate
