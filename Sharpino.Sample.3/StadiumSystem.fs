namespace Tonyx.SeatsBooking
open System.Threading.Tasks
open Sharpino.Commons
open Sharpino.EventBroker
open Sharpino.PgStorage
open Tonyx.SeatsBooking.SeatRow
open Tonyx.SeatsBooking.Stadium
open Tonyx.SeatsBooking.StadiumEvents
open Tonyx.SeatsBooking.StadiumCommands
open Tonyx.SeatsBooking.RowAggregateEvent
open Tonyx.SeatsBooking.RowAggregateCommand
open Tonyx.SeatsBooking.Infrastructure

open Tonyx.SeatsBooking
open Entities
open Sharpino
open Sharpino.CommandHandler
open Sharpino.Definitions
open System
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.Storage
open Sharpino.Core
open Sharpino.Utils

module StorageStadiumBookingSystem =
    
    let emptyMessageSender =
        fun queueName ->
            fun message ->
                ValueTask.CompletedTask

    type StadiumBookingSystem
        (eventStore: IEventStore<string>, messageSenders: MessageSenders, stadiumStateViewer: AggregateViewer<StadiumAggregate>, rowStateViewer: AggregateViewer<SeatsRowAggregate>) =

        let createInstance =
            taskResult {
                let exists = stadiumStateViewer Stadium.UniqueStadiumId
                match exists with
                | Ok _ ->
                    return () 
                | Error _ ->
                    let createStadium = Stadium([])
                    let! create = runInitAsync<StadiumAggregate, StadiumEvent, string> eventStore MessageSenders.NoSender (StadiumAggregate createStadium) None
                    return create
                }

        do
            createInstance
            |> Async.AwaitTask
            |> Async.RunSynchronously
            |> ignore
        new (eventStore: IEventStore<string>) =
            StadiumBookingSystem(eventStore, MessageSenders.NoSender, getAggregateStorageFreshStateViewer<StadiumAggregate, StadiumEvent, string > eventStore, getAggregateStorageFreshStateViewer<SeatsRowAggregate, RowAggregateEvent, string> eventStore)
        new (eventStore: IEventStore<string>, messageSenders: MessageSenders) =
            StadiumBookingSystem(eventStore, messageSenders, getAggregateStorageFreshStateViewer<StadiumAggregate, StadiumEvent, string > eventStore, getAggregateStorageFreshStateViewer<SeatsRowAggregate, RowAggregateEvent, string> eventStore)
        
        member this.AddRow (row: SeatsRow) =
             result {
                let addRowReference = StadiumCommand.AddRowReference row.Id
                let! result = runInitAndAggregateCommand<StadiumAggregate, StadiumEvent, SeatsRowAggregate, string> Stadium.UniqueStadiumId eventStore messageSenders (SeatsRowAggregate row) addRowReference
                return result
            }

        member this.BookSeats (rowId: Guid) (booking: Booking) =
            result {
                let bookSeat = RowAggregateCommand.BookSeats booking
                let! result =
                    runAggregateCommand<SeatsRowAggregate, RowAggregateEvent, string>
                        rowId eventStore messageSenders bookSeat
                return result
            }

        member this.BookSeatsNRows (rowsAndBookings: List<Guid * Booking>) =
            result {
                let bookSeatsCommands =
                    rowsAndBookings
                    |>> fun (_, booking) -> (BookSeats booking)  :> AggregateCommand<SeatsRowAggregate, RowAggregateEvent>
                let rowIDs = rowsAndBookings |>> fst
                // todo: should consider the total number of seats
                let! mustBeLessThanThreeRows =
                    rowsAndBookings.Length < 3
                    |> Result.ofBool "Can only book up to 2 rows at a time"
                let! result =
                    runNAggregateCommands<SeatsRowAggregate, RowAggregateEvent, string>
                        rowIDs
                        eventStore
                        messageSenders
                        bookSeatsCommands
                return result
            }

        member this.GetRow id =
            result {
                let! (_, SeatsRowAggregate rowState) = rowStateViewer id
                return rowState
            }
        member this.GetSeatsRowTO (id: Guid) =
            result {
                let! (_, SeatsRowAggregate rowState) = rowStateViewer id
                return rowState.ToSeatsRowTO ()
            }

        member this.AddSeat (rowId: Guid) (seat: Seat) =
            result {
                let! rowIdMustBeUnassigned =
                    seat.RowId.IsNone |> boolToResult "Seat already assigned to a row"
                let addSeat =
                    RowAggregateCommand.AddSeat {seat with RowId = rowId |> Some}
                let! result =
                    runAggregateCommand<SeatsRowAggregate, RowAggregateEvent, string>
                        rowId eventStore messageSenders addSeat
                return result
            }

        member this.RemoveSeat  (seat: Seat) =
            result {
                let! rowId =
                    seat.RowId |> Result.ofOption "Seat not assigned to a row"
                let removeSeat =
                    RowAggregateCommand.RemoveSeat seat
                let! result =
                    runAggregateCommand<SeatsRowAggregate, RowAggregateEvent, string>
                        rowId eventStore messageSenders removeSeat
                return result
            }

        member this.AddSeats (rowId: Guid) (seats: List<Seat>) =
            result {
                let addSeats = RowAggregateCommand.AddSeats seats
                let! result =
                    runAggregateCommand<SeatsRowAggregate, RowAggregateEvent, string>
                        rowId eventStore messageSenders addSeats
                return result
            }

        member this.AddSeatsToRows (rowAndSeats: List<Guid * List<Seat>>) =
            result {
                let addSeatsCommands =
                    rowAndSeats
                    |>> fun (_, seats) -> (AddSeats seats):> AggregateCommand<SeatsRowAggregate, RowAggregateEvent>
                let rowIDs = rowAndSeats |>> fst
                let! result =
                    runNAggregateCommands<SeatsRowAggregate, RowAggregateEvent, string>
                        rowIDs
                        eventStore
                        messageSenders
                        addSeatsCommands
                return result
            }

        member this.GetAllRowsSeatsTo () =
            result {
                let! (_, StadiumAggregate stadiumState) = stadiumStateViewer Stadium.UniqueStadiumId
                let rowReferences = stadiumState.GetRowReferences ()
                let! rowsTos =
                    rowReferences
                    |> List.traverseResultM (fun  rowId -> this.GetSeatsRowTO rowId)
                return rowsTos
            }

        member this.GetAllRowReferences () =
            result {
                let! (_, StadiumAggregate stadiumState) = stadiumStateViewer Stadium.UniqueStadiumId
                return stadiumState.GetRowReferences ()
            }
        

        member this.AddInvariant (rowId: Guid) (invariant: InvariantContainer) =
            let addInvariant = RowAggregateCommand.AddInvariant invariant
            result {
                let! result =
                    runAggregateCommand<SeatsRowAggregate, RowAggregateEvent, string>
                        rowId eventStore messageSenders addInvariant
                return result
            }

        member this.RemoveInvariant (rowId: Guid) (invariant: InvariantContainer) =
            let removeInvariant = RowAggregateCommand.RemoveInvariant invariant
            result {
                let! result =
                    runAggregateCommand<SeatsRowAggregate, RowAggregateEvent, string>
                        rowId eventStore messageSenders removeInvariant
                return result
            }
