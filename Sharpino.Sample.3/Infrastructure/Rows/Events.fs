namespace Tonyx.SeatsBooking

open FsToolkit.ErrorHandling
open Sharpino.Utils
open Sharpino
open Sharpino.Core
open Sharpino.Commons
open Sharpino.Definitions
open Sharpino.Lib.Core.Commons
open Tonyx.SeatsBooking
open Tonyx.SeatsBooking.SeatRow
open Tonyx.SeatsBooking.Infrastructure
open Entities
open Utils

module RowAggregateEvent =
    type RowAggregateEvent =
        | SeatBooked of Booking
        | SeatAdded of Seat
        | SeatsAdded of List<Seat>
        | SeatRemoved of Seat
        | InvariantAdded of InvariantContainer
        | InvariantRemoved of InvariantContainer
        | RowAggregateNoOp
            interface Event<SeatsRowAggregate> with
                member this.Process (SeatsRowAggregate x) =
                    match this with
                    | SeatBooked booking ->
                        x.BookSeats booking |> Result.map SeatsRowAggregate
                    | SeatAdded seat ->
                        x.AddSeat seat |> Result.map SeatsRowAggregate
                    | SeatRemoved seat ->
                        x.RemoveSeat seat |> Result.map SeatsRowAggregate
                    | SeatsAdded seats ->
                        x.AddSeats seats |> Result.map SeatsRowAggregate
                    | InvariantAdded invariant ->
                        x.AddInvariant invariant |> Result.map SeatsRowAggregate
                    | InvariantRemoved invariant ->
                        x.RemoveInvariant invariant |> Result.map SeatsRowAggregate
                    | RowAggregateNoOp -> Ok (SeatsRowAggregate x)

        member this.Serialize =
            this |> jsonPSerializer.Serialize
        static member Deserialize x =
            jsonPSerializer.Deserialize<RowAggregateEvent> x
