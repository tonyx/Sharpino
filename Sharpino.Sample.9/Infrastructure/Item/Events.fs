namespace Sharpino.Sample._9
open Sharpino.Commons
open Sharpino.Core
open Sharpino.Sample._9.Item
open Sharpino.Sample._9.Infrastructure

module Events =
    type ItemEvent =
        | Renamed of string
        | ChangedDescription of string
        | ReferenceCounterDecremented of int
        | ReferenceCounterIncremented of int
        | ItemNoOp
        interface Event<ItemAggregate> with
            member this.Process (ItemAggregate item) =
                match this with
                | Renamed name -> item.Rename name |> Result.map ItemAggregate
                | ChangedDescription description -> item.ChangeDescription description |> Result.map ItemAggregate
                | ReferenceCounterDecremented i -> item.DecrementReferenceCounter i |> Result.map ItemAggregate
                | ReferenceCounterIncremented i -> item.IncrementReferenceCounter i |> Result.map ItemAggregate
                | ItemNoOp -> Ok (ItemAggregate item)
            
        static member Deserialize x =
            jsonPSerializer.Deserialize<ItemEvent> x
        member this.Serialize =
            jsonPSerializer.Serialize this
