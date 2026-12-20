namespace Sharpino.Sample._9

open System
open Sharpino.Commons
open Sharpino.Core
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.Sample._9.Reservation
open Sharpino.Sample._9.Infrastructure

module ReservationEvents =
    type ReservationEvents =
        | ItemClosed of Guid
        | ReservationNoOp
        interface Event<ReservationAggregate> with
            member this.Process (ReservationAggregate x) = 
                match this with
                | ItemClosed id ->
                    x.CloseItem id |> Result.map ReservationAggregate
                | ReservationNoOp ->
                    Ok (ReservationAggregate x)
                
        static member Deserialize x =
            jsonPSerializer.Deserialize<ReservationEvents> x
        member this.Serialize =
            jsonPSerializer.Serialize this
