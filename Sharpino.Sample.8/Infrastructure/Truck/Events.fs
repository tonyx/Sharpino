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
open Sharpino.TransportTycoon.Transporter

module TruckEvents =
    type TruckEvents =
        | SiteSet of Guid
        | TruckNoOp
            interface Event<TransporterAggregate> with
                member this.Process (TransporterAggregate x) =
                    match this with
                    | SiteSet siteId ->
                        x.SetSite siteId |> Result.map TransporterAggregate
                    | TruckNoOp ->
                        Ok (TransporterAggregate x)
           static member Deserialize x =
                jsonPSerializer.Deserialize<TruckEvents> x
           member this.Serialize =
                jsonPSerializer.Serialize this
