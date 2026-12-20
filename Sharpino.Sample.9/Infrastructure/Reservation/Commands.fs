namespace Sharpino.Sample._9

open System
open Sharpino.Core

open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.Sample._9.Reservation
open Sharpino.Sample._9.ReservationEvents
open Sharpino.Sample._9.Infrastructure

module ReservationCommands =
    type ReservationCommands =
        | CloseItem of Guid
            interface AggregateCommand<ReservationAggregate, ReservationEvents> with
                member this.Execute (ReservationAggregate reservation) =
                    match this with
                    | CloseItem id ->
                        reservation.CloseItem id
                        |> Result.map (fun x -> (ReservationAggregate x, [ItemClosed id]))
                member this.Undoer =
                    None
