module Sharpino.Sample._9.Test

open System.Threading
open Expecto
open ItemManager
open ItemManager.Common
open Sharpino.CommandHandler
open Sharpino.EventBroker
open Sharpino.RabbitMq
open Sharpino.Sample._9.BalanceConsumer
open Sharpino.Sample._9.CourseConsumer
open Sharpino.Sample._9.Events
open Sharpino.Sample._9.Item
open Sharpino.Sample._9.ItemConsumer
open Sharpino.Sample._9.ReservationConsumer
open Sharpino.Sample._9.Reservation
open Sharpino.Sample._9.Infrastructure
open Sharpino.TestUtils
open Sharpino.Cache
open Sharpino.Sanitizer

open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting

let pgStorageItemViewer = getAggregateStorageFreshStateViewer<ItemAggregate, ItemEvent, string> pgEventStore
let memoryStorageItemViewer = getAggregateStorageFreshStateViewer<ItemAggregate, ItemEvent, string> memEventStore

let pgStorageReservationViewer = getAggregateStorageFreshStateViewer<ReservationAggregate, ReservationEvents.ReservationEvents, string> pgEventStore
let memoryStorageReservationViewer = getAggregateStorageFreshStateViewer<ReservationAggregate, ReservationEvents.ReservationEvents, string> memEventStore

#if RABBITMQ
let itemConsumer =
    host.Services.GetServices<IHostedService>()
    |> Seq.find (fun s -> s.GetType() = typeof<ItemConsumer>)
    :?> ItemConsumer

let reservationConsumer =
    host.Services.GetServices<IHostedService>()
    |> Seq.find (fun s -> s.GetType() = typeof<ReservationConsumer>)
    :?> ReservationConsumer

reservationConsumer.SetFallbackAggregateStateRetriever (getAggregateStorageFreshStateViewer<ReservationAggregate, ReservationEvents.ReservationEvents, string> pgEventStore)
itemConsumer.SetFallbackAggregateStateRetriever (getAggregateStorageFreshStateViewer<ItemAggregate, ItemEvent, string> pgEventStore)

let rabbitMqItemStateViewer = itemConsumer.GetAggregateState
let rabbitMqReservationStateViewer = reservationConsumer.GetAggregateState

let aggregateMessageSenders = System.Collections.Generic.Dictionary<string, MessageSender>()

let itemMessageSender =
    let streamName = ItemAggregate.Version + ItemAggregate.StorageName
    mkMessageSender "127.0.0.1" streamName
    |> Result.get

let reservationMessageSender =
    let streamName = ReservationAggregate.Version + ReservationAggregate.StorageName
    mkMessageSender "127.0.0.1" streamName
    |> Result.get

aggregateMessageSenders.Add(ItemAggregate.Version+ItemAggregate.StorageName, itemMessageSender)
aggregateMessageSenders.Add(ReservationAggregate.Version+ReservationAggregate.StorageName, reservationMessageSender)

let messageSenders =
    MessageSenders.MessageSender
        (fun queueName ->
            let sender = aggregateMessageSenders.TryGetValue(queueName)
            match sender with
            | true, sender -> sender |> Ok
            | _ -> (sprintf "not found %s" queueName) |> Error
        )    

#endif

let instances =
    [
        #if RABBITMQ
            (fun () -> setUp pgEventStore),  ItemManager(pgEventStore, rabbitMqItemStateViewer, rabbitMqReservationStateViewer, messageSenders), 100
        #else
            (fun () -> setUp(pgEventStore)), ItemManager(pgEventStore, pgStorageItemViewer, pgStorageReservationViewer), 0
            (fun () -> setUp(memEventStore)),  ItemManager(memEventStore, memoryStorageItemViewer, memoryStorageReservationViewer), 0
        #endif
    ]

[<Tests>]
let tests =
    testList "Sharpino.Sample._9" [
        multipleTestCase "create a new item - Ok" instances <| fun (setUp, itemManger, delay) ->
            setUp()
            let item = Item.MkItem ("name", "description")
            let addItem = itemManger.AddItem item
            Expect.isOk addItem "should be ok"
            
            Async.Sleep delay |> Async.RunSynchronously
            let tryGetItem = itemManger.GetItem item.Id
            Expect.isOk tryGetItem "should be ok"
            
        multipleTestCase "create and delete an Item" instances <| fun (setUp, itemManger, delay) ->
            setUp()
            let item = Item.MkItem ("name", "description")
            let addItem = itemManger.AddItem item
            Expect.isOk addItem "should be ok"
            
            Async.Sleep (delay |> int) |> Async.RunSynchronously
            let tryGetItem = itemManger.GetItem item.Id
            Expect.isOk tryGetItem "should be ok"
            let deleteItem = itemManger.DeleteItem item.Id
            Expect.isOk deleteItem "should be ok"
            Async.Sleep (delay |> int) |> Async.RunSynchronously
            let retrieveItem = itemManger.GetItem item.Id
            Expect.isError retrieveItem "should be error"
            
        multipleTestCase "create and delete an Item - Async" instances <| fun (setUp, itemManger, delay) ->
            setUp()
            let item = Item.MkItem ("name", "description")
            let addItem = itemManger.AddItem item
            Expect.isOk addItem "should be ok"
            
            Async.Sleep (delay |> int) |> Async.RunSynchronously
            let tryGetItem = itemManger.GetItem item.Id
            Expect.isOk tryGetItem "should be ok"
            let deleteItem = itemManger.DeleteItemAsync item.Id |> Async.AwaitTask |> Async.RunSynchronously
            Expect.isOk deleteItem "should be ok"
            Async.Sleep (delay |> int) |> Async.RunSynchronously
            let retrieveItem = itemManger.GetItem item.Id
            Expect.isError retrieveItem "should be error"
        
        // placeholder to investigate the unneeded "resync" issue in rabbitmq message sending infrastructure
        multipleTestCase "create an item and open a reservation. The counter should be 1" instances <| fun (setUp, itemManger, delay) ->
            setUp()
            let item = Item.MkItem ("name", "description")
            let addItem = itemManger.AddItem item
            Expect.isOk addItem "should be ok"
            Async.Sleep delay |> Async.RunSynchronously
            let tryGetItem = itemManger.GetItem item.Id
            Expect.isOk tryGetItem "should be ok"
            
            let reservation = Reservation.Reservation.MkReservation [item.Id] |> Result.get
            let addReservation = itemManger.AddReservation reservation
            Expect.isOk addReservation "should be ok"
            Async.Sleep delay |> Async.RunSynchronously
            let retrieveItem = itemManger.GetItem item.Id
            Expect.isOk retrieveItem "should be ok"
            let item = retrieveItem.OkValue
            Expect.equal item.ReferencesCounter 1 "should be 1"
            
        multipleTestCase "create two items and an open reservation for both. Both the counters should be 1" instances <| fun (setUp, itemManger, delay) ->
            setUp ()
            let item1 = Item.MkItem ("name", "description")
            let addItem1 = itemManger.AddItem item1
            Expect.isOk addItem1 "should be ok"
            Async.Sleep delay |> Async.RunSynchronously
            let tryGetItem1 = itemManger.GetItem item1.Id
            Expect.isOk tryGetItem1 "should be ok"
            
            let item2 = Item.MkItem ("name", "description")
            let addItem2 = itemManger.AddItem item2
            Expect.isOk addItem2 "should be ok"
            Async.Sleep delay |> Async.RunSynchronously
            let tryGetItem2 = itemManger.GetItem item2.Id
            Expect.isOk tryGetItem2 "should be ok"
            
            let reservation = Reservation.Reservation.MkReservation [item1.Id; item2.Id] |> Result.get
            let addReservation = itemManger.AddReservation reservation
            Expect.isOk addReservation "should be ok"
           
            Async.Sleep delay |> Async.RunSynchronously
            let retrieveItem1 = itemManger.GetItem item1.Id
            Expect.equal retrieveItem1.OkValue.ReferencesCounter 1 "should be 1"
            
            let retrieveItem2 = itemManger.GetItem item2.Id
            Expect.equal retrieveItem2.OkValue.ReferencesCounter 1 "should be 1"
        
        // todo focus and handle this here
        multipleTestCase "when an item has a reservation to it then it cannot be deleted - Error" instances <| fun (setUp, itemManager, delay) ->
            setUp ()
            let item = Item.MkItem ("name", "description")
            let addItem = itemManager.AddItem item
            Expect.isOk addItem "should be ok"
            
            let reservation = Reservation.Reservation.MkReservation [item.Id] |> Result.get
            let addReservation = itemManager.AddReservation reservation
            Async.Sleep delay |> Async.RunSynchronously
            let retrievedItem = itemManager.GetItem item.Id |> Result.get
            Expect.equal retrievedItem.ReferencesCounter 1 "should be equal"
            
            Async.Sleep delay |> Async.RunSynchronously
            let tryDeleteItem = itemManager.DeleteItem item.Id
            Expect.isError tryDeleteItem "should be error"
       
        multipleTestCase "add an item and a reservation to it, then close the item in the reservation and the item can be deleted - Ok" instances <| fun (setUp, itemManager, delay) ->
            setUp ()
            let item = Item.MkItem ("name", "description")
            let addItem = itemManager.AddItem item
            Expect.isOk addItem "should be ok"
            
            let reservation = Reservation.Reservation.MkReservation [item.Id] |> Result.get
            let addReservation = itemManager.AddReservation reservation
            Async.Sleep delay |> Async.RunSynchronously
            let retrievedItem = itemManager.GetItem item.Id |> Result.get
            Expect.equal retrievedItem.ReferencesCounter 1 "should be equal"
            
            let closeReservation = itemManager.CloseItemInReservation reservation.Id item.Id
            Expect.isOk closeReservation "should be ok"
            
            Async.Sleep delay |> Async.RunSynchronously
            let retrieveReservation = itemManager.GetReservation reservation.Id
            Expect.isOk retrieveReservation "should be ok"
           
            let itemsInReservation = retrieveReservation.OkValue.Reservations
            Expect.isTrue (itemsInReservation |> List.forall _.IsClosed) "should be true"
            
            let tryDeleteItem = itemManager.DeleteItem item.Id
            Expect.isOk tryDeleteItem "should be ok"
            
            Async.Sleep delay |> Async.RunSynchronously
            let retrieveItem = itemManager.GetItem item.Id
            Expect.isError retrieveItem "should be error"

        testCase "Sanitization How-To: Item stream with corrupted event is healed via ItemNoOp" <| fun _ ->
            setUp pgEventStore
            let itemManager = ItemManager(pgEventStore, pgStorageItemViewer, pgStorageReservationViewer)
            let item = Item.MkItem ("Widget", "A test widget")
            let addItem = itemManager.AddItem item
            Expect.isOk addItem "Item added successfully"

            let lastEventId = pgEventStore.TryGetLastAggregateEventId ItemAggregate.Version ItemAggregate.StorageName item.Id |> Option.defaultValue 0

            // Inject corrupt event into item aggregate stream
            let corruptJson = """{"Case":"InvalidItemEvent","Item":999}"""
            let insertRes =
                pgEventStore.AddAggregateEventsMd
                    lastEventId ItemAggregate.Version ItemAggregate.StorageName item.Id "corrupt test" [corruptJson]
            Expect.isOk insertRes "Corrupt event inserted"

            // Unforgiving evolve fails
            AggregateCache3.Instance.Clear()
            let itemStateRes = itemManager.GetItem item.Id
            Expect.isError itemStateRes "Unforgiving evolve should fail on corrupt event"

            // Run aggregate sanitization using ItemNoOp
            let sanitizeRes =
                Sharpino.Sanitizer.sanitizeAggregateStream<ItemAggregate, ItemEvent, string>
                    pgEventStore
                    item.Id
                    ItemEvent.ItemNoOp
                    None

            Expect.isOk sanitizeRes "Sanitization should succeed"
            let report = sanitizeRes |> Result.get
            Expect.isFalse report.IsClean "Stream was repaired"
            Expect.equal report.Actions.Length 1 "Exactly 1 corrupted event was patched to ItemNoOp"

            // Clear cache and retrieve again -> now succeeds
            AggregateCache3.Instance.Clear()
            let cleanItemRes = itemManager.GetItem item.Id
            Expect.isOk cleanItemRes "Should successfully rebuild aggregate after sanitization"
            Expect.equal cleanItemRes.OkValue.Name "Widget" "Item name matches"
    ]
    |> testSequenced
    
