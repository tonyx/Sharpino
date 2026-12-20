module Sharpino.Sample._9.ItemManager

open System.Threading.Tasks
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.Sample._9.Commands
open Sharpino.Sample._9.Events
open Sharpino.Sample._9.Item
open Sharpino.Sample._9.Infrastructure
open Sharpino.Storage
open Sharpino
open System


type ItemManager (eventStore: IEventStore<string>, itemViewer: AggregateViewer<ItemAggregate>, reservationViewer: AggregateViewer<ReservationAggregate>, messageSender: MessageSenders ) =
    new (eventStore: IEventStore<string>, itemViewer: AggregateViewer<ItemAggregate>, reservationViewer: AggregateViewer<ReservationAggregate>) =
        ItemManager (eventStore, itemViewer, reservationViewer, MessageSenders.NoSender)
        
    member this.AddItem (item: Item) =
        result {
            return!
                runInit<ItemAggregate, ItemEvent, string> eventStore messageSender (ItemAggregate item)
        }
    
    member this.GetItem (id: Guid) =
        result {
            let! (_, ItemAggregate item) = itemViewer id
            return item
        }
    
    member this.GetReservation (id: Guid) =
        result {
            let! (_, ReservationAggregate reservation) = reservationViewer id
            return reservation
        }
        
    member this.DeleteItem (id: Guid) =
        result {
            return!
                runDelete<ItemAggregate, ItemEvent, string> eventStore messageSender id (fun (ItemAggregate item) -> item.ReferencesCounter = 0)
        }
    
    member this.DeleteItemAsync (id: Guid) =
        taskResult {
            return!
                runDeleteAsync<ItemAggregate, ItemEvent, string> eventStore messageSender id (fun (ItemAggregate item) -> item.ReferencesCounter = 0) None
        }
        
    member this.AddReservation (reservation: Reservation.Reservation) =
        result {
            let itemIds =
                reservation.Reservations
                |> List.filter _.IsOpen
                |>> (fun (Open x) -> x)
            let incrementCountersCommands: List<AggregateCommand<ItemAggregate, ItemEvent>> =
                itemIds |> List.map (fun _ -> ItemCommands.IncrementReferenceCounter 1)
            
            let! result =   
                runInitAndNAggregateCommandsMd<ItemAggregate, ItemEvent, ReservationAggregate, string>
                    itemIds eventStore messageSender (ReservationAggregate reservation) "adding reservation" incrementCountersCommands
            return result    
        }
    
    member this.CloseItemInReservation reservationId itemId =
        result {
            let! (_, ReservationAggregate reservation) = reservationViewer reservationId
            let! (_, ItemAggregate item) = itemViewer itemId
            let! itemBelongsToReservationAndIsOpen =
                reservation.Reservations
                |> List.exists _.IsOpen
                |>
                Result.ofBool "Item does not belong to reservation or is already closed"
        
            let decrementCounter = ItemCommands.DecrementReferenceCounter 1
            let closeItem = ReservationCommands.CloseItem item.Id
            
            return! 
                runTwoAggregateCommandsMd<ItemAggregate, ItemEvent, ReservationAggregate, ReservationEvents.ReservationEvents, string> item.Id reservationId eventStore messageSender String.Empty decrementCounter closeItem
        }    
            
        
            