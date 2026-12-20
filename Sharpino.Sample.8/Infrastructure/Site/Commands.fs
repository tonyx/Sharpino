namespace Sharpino.TransportTycoon
open Sharpino.TransportTycoon
open Sharpino.TransportTycoon.Site
open Sharpino.TransportTycoon.SiteEvents
open Sharpino.TransportTycoon.Infrastructure
open System
open Sharpino
open Sharpino.Commons
open Sharpino.Core
open Sharpino.TransportTycoon.Definitions
open FSharpPlus
open FSharpPlus.Operators
open FsToolkit.ErrorHandling

module SiteCommands =
    type SiteCommands =
        | PlaceTruck of Guid
        | AddConnection of Connection
            interface AggregateCommand<SiteAggregate, SiteEvents> with
                member this.Execute (SiteAggregate site) =
                    match this with
                    | PlaceTruck truckRef -> 
                        site.PlaceTruck truckRef
                        |> Result.map (fun x -> (SiteAggregate x, [TruckPlaced truckRef]))
                    | AddConnection connection ->
                        site.AddConnection connection
                        |> Result.map (fun x -> (SiteAggregate x, [ConnectionAdded connection]))
                member this.Undoer = None
