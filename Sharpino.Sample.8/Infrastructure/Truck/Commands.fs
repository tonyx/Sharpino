namespace Sharpino.TransportTycoon

open System
open Sharpino
open Sharpino.Commons
open Sharpino.Core
open Sharpino.TransportTycoon.Definitions
open FSharpPlus
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.TransportTycoon.Transporter
open Sharpino.TransportTycoon.TruckEvents
open Sharpino.TransportTycoon.Infrastructure

module TruckCommands =
    type TruckCommands =
        SetSite of Guid
            interface AggregateCommand<TransporterAggregate, TruckEvents> with
                member this.Execute (TransporterAggregate x) =
                    match this with
                    | SetSite siteId ->
                        x.SetSite siteId
                        |> Result.map (fun x -> (TransporterAggregate x, [SiteSet siteId]))
                member this.Undoer = None
