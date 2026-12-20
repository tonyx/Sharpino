namespace Tonyx.SeatsBooking
open Tonyx.SeatsBooking.Stadium
open Tonyx.SeatsBooking.Infrastructure
open Sharpino.Definitions
open Sharpino.Core
open Sharpino.Utils
open Sharpino.Commons
open System

module StadiumEvents =
    type StadiumEvent =
        | RowReferenceAdded of Guid
        | RowReferenceRemoved of Guid
        | StadiumNoOp
            interface Event<StadiumAggregate> with
                member this.Process (StadiumAggregate x) =
                    match this with
                    | RowReferenceAdded id ->
                        x.AddRowReference id |> Result.map StadiumAggregate
                    | RowReferenceRemoved id ->
                        x.RemoveRowReference id |> Result.map StadiumAggregate
                    | StadiumNoOp -> Ok (StadiumAggregate x)

        static member Deserialize (json: Json) =
            jsonPSerializer.Deserialize<StadiumEvent> json
        member this.Serialize =
            this
            |> jsonPSerializer.Serialize
