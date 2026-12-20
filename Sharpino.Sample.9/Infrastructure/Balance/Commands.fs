namespace Sharpino.Sample._9

open System
open Sharpino
open Sharpino.Commons
open Sharpino.Core
open Sharpino.Sample._9.Balance
open Sharpino.Sample._9.BalanceEvents
open Sharpino.Sample._9.Infrastructure

module BalanceCommands =
    type BalanceCommands =
        | AddAmount of decimal
        | PayCourseCreationFee of Guid
        | PayCourseCancellationFee of Guid
        interface AggregateCommand<BalanceAggregate, BalanceEvents> with
            member this.Execute (BalanceAggregate balance) =
                match this with
                | AddAmount amount ->
                    balance.AddAmount amount
                    |> Result.map (fun i -> (BalanceAggregate i, [AmountAdded amount]))
                | PayCourseCreationFee id ->
                    balance.PayCourseCreationFee id
                    |> Result.map (fun i -> (BalanceAggregate i, [CourseCreationFeePaid id]))
                | PayCourseCancellationFee id ->
                    balance.PayCourseCancellationFee id
                    |> Result.map (fun i -> (BalanceAggregate i, [CourseCancellationFeePaid id]))
            member this.Undoer =
                None
