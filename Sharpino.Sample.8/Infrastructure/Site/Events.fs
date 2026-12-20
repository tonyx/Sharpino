namespace Sharpino.TransportTycoon
open Sharpino.TransportTycoon
open Sharpino.TransportTycoon.Site
open Sharpino.TransportTycoon.Infrastructure
open System
open Sharpino
open Sharpino.Commons
open Sharpino.Core
open Sharpino.TransportTycoon.Definitions
open FSharpPlus
open FSharpPlus.Operators
open FsToolkit.ErrorHandling

module SiteEvents =
    type SiteEvents =
        | TruckPlaced of Guid
        | ConnectionAdded of Connection
        | SiteNoOp
            interface Event<SiteAggregate> with
                member this.Process (SiteAggregate x) =
                    match this with
                    | TruckPlaced truckRef ->
                        x.PlaceTruck truckRef |> Result.map SiteAggregate
                    | ConnectionAdded connection ->
                        x.AddConnection connection |> Result.map SiteAggregate
                    | SiteNoOp ->
                        Ok (SiteAggregate x)
           static member Deserialize x =
                jsonPSerializer.Deserialize<SiteEvents> x
           member this.Serialize =
                jsonPSerializer.Serialize this
