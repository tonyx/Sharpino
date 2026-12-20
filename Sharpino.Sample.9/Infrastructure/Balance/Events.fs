namespace Sharpino.Sample._9

open System
open Sharpino.Commons
open Sharpino.Core
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.Sample._9.Balance
open Sharpino.Sample._9.Infrastructure

module BalanceEvents =
    type BalanceEvents =
        | AmountAdded of decimal
        | CourseCreationFeePaid of Guid
        | CourseCancellationFeePaid of Guid
        | BalanceNoOp
        interface Event<BalanceAggregate> with
            member this.Process (BalanceAggregate balance) =
                match this with
                | AmountAdded amount -> balance.AddAmount amount |> Result.map BalanceAggregate
                | CourseCreationFeePaid id -> balance.PayCourseCreationFee id |> Result.map BalanceAggregate
                | CourseCancellationFeePaid id -> balance.PayCourseCancellationFee id |> Result.map BalanceAggregate
                | BalanceNoOp -> Ok (BalanceAggregate balance)
       
        static member Deserialize x =
            jsonPSerializer.Deserialize<BalanceEvents> x
        member this.Serialize =
            jsonPSerializer.Serialize this
