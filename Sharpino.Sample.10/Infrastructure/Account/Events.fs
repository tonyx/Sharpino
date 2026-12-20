namespace Sharpino.Sample._10.Models
open System
open FsToolkit.ErrorHandling
open Sharpino.Commons
open Sharpino.Core
open Sharpino.Sample._10.Models.Account
open Sharpino.Sample._10.Infrastructure

module AccountEvents =
    type AccountEvents =
        | AmountAdded of int
        | AmountRemoved of int
        | AccountNoOp
        interface Event<AccountAggregate> with
            member this.Process (AccountAggregate account) =
                match this with
                | AmountAdded amount -> account.AddAmount amount |> Result.map AccountAggregate
                | AmountRemoved amount -> account.AddAmount (-amount) |> Result.map AccountAggregate
                | AccountNoOp -> Ok (AccountAggregate account)
        static member Deserialize x =
            binarySerializer.Deserialize<AccountEvents> x
        member this.Serialize =
            binarySerializer.Serialize this
