namespace Tonyx.SeatsBooking
open FsToolkit.ErrorHandling
open Sharpino.Utils
open Sharpino
open Sharpino.Core
open System
open Tonyx.SeatsBooking
open Entities
open Tonyx.SeatsBooking.RowAggregateEvent
open Tonyx.SeatsBooking.SeatRow
open Tonyx.SeatsBooking.Infrastructure

module RowAggregateCommand =
    type RowAggregateCommand =
        | BookSeats of Booking
        | AddSeat of Seat
        | AddSeats of List<Seat>
        | RemoveSeat of Seat
        | AddInvariant of InvariantContainer
        | RemoveInvariant of InvariantContainer
            interface AggregateCommand<SeatsRowAggregate, RowAggregateEvent> with
                member this.Execute (SeatsRowAggregate x) =
                    match this with
                    | BookSeats booking ->
                        x.BookSeats booking
                        |> Result.map (fun s -> (SeatsRowAggregate s, [SeatBooked booking]))
                    | AddSeat seat ->
                        x.AddSeat seat
                        |> Result.map (fun s -> (SeatsRowAggregate s, [SeatAdded seat]))
                    | RemoveSeat seat ->
                        x.RemoveSeat seat
                        |> Result.map (fun s -> (SeatsRowAggregate s, [SeatRemoved seat]))
                    | AddSeats seats ->
                        x.AddSeats seats
                        |> Result.map (fun s -> (SeatsRowAggregate s, [SeatsAdded seats]))
                    | AddInvariant invariant ->
                        x.AddInvariant invariant
                        |> Result.map (fun s -> (SeatsRowAggregate s, [InvariantAdded invariant]))
                    | RemoveInvariant invariant ->
                        x.RemoveInvariant invariant
                        |> Result.map (fun s -> (SeatsRowAggregate s, [InvariantRemoved invariant]))
                member this.Undoer =
                    None
