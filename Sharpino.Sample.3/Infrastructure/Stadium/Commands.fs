namespace Tonyx.SeatsBooking
open Tonyx.SeatsBooking.Stadium
open Tonyx.SeatsBooking.StadiumEvents
open Tonyx.SeatsBooking.Infrastructure
open FsToolkit.ErrorHandling
open Sharpino.Core
open System

module StadiumCommands =
    type StadiumCommand =
        | AddRowReference of Guid
        | RemoveRowReference of Guid
            interface AggregateCommand<StadiumAggregate, StadiumEvent> with
                member this.Execute (StadiumAggregate x) =
                    match this with
                    | AddRowReference id ->
                        x.AddRowReference id
                        |> Result.map (fun s -> (StadiumAggregate s, [StadiumEvent.RowReferenceAdded id]))
                    | RemoveRowReference id ->
                        x.RemoveRowReference id
                        |> Result.map (fun s -> (StadiumAggregate s, [StadiumEvent.RowReferenceRemoved id]))
                member this.Undoer = None
