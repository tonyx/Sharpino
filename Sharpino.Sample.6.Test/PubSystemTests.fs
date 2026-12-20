module Tests

open System.Threading
open System.Threading.Tasks
open Expecto
open Sharpino
open Sharpino.CommandHandler
open Sharpino.EventBroker
open Sharpino.MemoryStorage
open Sharpino.PgStorage
open Sharpino.RabbitMq
open Sharpino.Storage
open Sharpino.TestUtils
open Tonyx.Sharpino.Pub
open Tonyx.Sharpino.Pub.DishConsumer
open Tonyx.Sharpino.Pub.IngredientConsumer
open Tonyx.Sharpino.Pub.Supplier
open Tonyx.Sharpino.Pub.Infrastructure
open System
open Sharpino.Cache
open DotNetEnv

open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open Tonyx.Sharpino.Pub.SupplierConsumer

Env.Load()
let connection = Environment.GetEnvironmentVariable("CONNECTION_STRING")

let memEventStore: IEventStore<string> = MemoryStorage()
let pgEventStore: IEventStore<string> = PgEventStore(connection)

#if RABBITMQ
let hostBuilder = 
    Host.CreateDefaultBuilder()
        .ConfigureServices(fun (services: IServiceCollection) ->
            services.AddSingleton<RabbitMqReceiver>() |> ignore
            services.AddHostedService<DishConsumer>() |> ignore
            services.AddHostedService<IngredientConsumer>() |> ignore
            services.AddHostedService<SupplierConsumer>() |> ignore
            ()
        )
    
let host = hostBuilder.Build()
let hostTask = host.StartAsync()
let services = host.Services

let dishConsumer =
    host.Services.GetServices<IHostedService>()
    |> Seq.find (fun s -> s.GetType() = typeof<DishConsumer>)
    :?> DishConsumer

dishConsumer.SetFallbackAggregateStateRetriever (getAggregateStorageFreshStateViewer<DishAggregate, DishEvents, string> pgEventStore)    

let ingredientConsumer =
    host.Services.GetServices<IHostedService>()
    |> Seq.find (fun s -> s.GetType() = typeof<IngredientConsumer>)
    :?> IngredientConsumer

ingredientConsumer.SetFallbackAggregateStateRetriever (getAggregateStorageFreshStateViewer<IngredientAggregate, IngredientEvents, string> pgEventStore)    

let supplierConsumer =
    host.Services.GetServices<IHostedService>()
    |> Seq.find (fun s -> s.GetType() = typeof<SupplierConsumer>)
    :?> SupplierConsumer

supplierConsumer.SetFallbackAggregateStateRetriever (getAggregateStorageFreshStateViewer<SupplierAggregate, SupplierEvents, string> pgEventStore)

let aggregateMessageSenders = System.Collections.Generic.Dictionary<string, MessageSender>()

let dishMessageSender =
    mkMessageSender "127.0.0.1" "_01_dish" |> Result.get
    
let ingredientMessageSender =
    mkMessageSender "127.0.0.1" "_01_ingredient" |> Result.get
    
let supplierMessageSender =
    mkMessageSender "127.0.0.1" "_01_supplier" |> Result.get

aggregateMessageSenders.Add("_01_dish", dishMessageSender)
aggregateMessageSenders.Add("_01_ingredient", ingredientMessageSender)
aggregateMessageSenders.Add("_01_supplier", supplierMessageSender)

let rabbitMQmessageSender =
    MessageSenders.MessageSender
        (fun queueName ->
            let sender = aggregateMessageSenders.TryGetValue(queueName)
            match sender with
            | true, sender -> sender |> Ok
            | _ -> (sprintf "not found %s" queueName) |> Error)
#endif

[<Tests>]
let tests =
    
    let setUp () =
        memEventStore.ResetAggregateStream IngredientAggregate.Version IngredientAggregate.StorageName
        memEventStore.ResetAggregateStream DishAggregate.Version DishAggregate.StorageName
        memEventStore.ResetAggregateStream SupplierAggregate.Version SupplierAggregate.StorageName
        pgEventStore.ResetAggregateStream IngredientAggregate.Version IngredientAggregate.StorageName
        pgEventStore.ResetAggregateStream DishAggregate.Version DishAggregate.StorageName
        pgEventStore.ResetAggregateStream SupplierAggregate.Version SupplierAggregate.StorageName
        AggregateCache3.Instance.Clear ()
        DetailsCache.Instance.Clear ()
        
    let emptyMessageSender =
        fun queueName ->
            fun message ->
                ValueTask.CompletedTask
    let storages = [
         #if RABBITMQ
            PubSystem.PubSystem(pgEventStore, rabbitMQmessageSender, getAggregateStorageFreshStateViewer<IngredientAggregate, IngredientEvents, string> pgEventStore), pgEventStore, rabbitMQmessageSender, 100, 0
         #else
            PubSystem.PubSystem(pgEventStore, MessageSenders.NoSender, getAggregateStorageFreshStateViewer<IngredientAggregate, IngredientEvents, string> pgEventStore), pgEventStore, emptyMessageSender, 0, 0
            PubSystem.PubSystem
                (pgEventStore, MessageSenders.NoSender, (fun (id: Guid) -> (getAggregateStorageFreshStateViewerAsync<IngredientAggregate, IngredientEvents, string> pgEventStore None id |> Async.AwaitTask |> Async.RunSynchronously))),
                 pgEventStore, emptyMessageSender, 0, 100
         #endif
    ]
   
    testList "sharpino kitchen examples" [
        multipleTestCase "initial state of kitchen is with no dishes" storages  <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
            
            let dishes = pubSystem.GetAllDishes()
            Expect.isOk dishes "should be ok"
            let result = dishes.OkValue
            Expect.equal (result |> List.length) 0 "should be equal"

        multipleTestCase "add a dish and retrieve it - OK" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
        
            let dish = Dish(Guid.NewGuid(), "test", [])
            let addDish = pubSystem.AddDish dish
            Expect.isOk addDish "should be ok"
            Thread.Sleep delay
            let retrievedDish = pubSystem.GetAllDishes()
            Expect.isOk retrievedDish "should be ok"
            let result = retrievedDish.OkValue
            Expect.equal (result |> List.length) 1 "should be equal"
            let retrievedDish = result |> List.head
            Expect.equal retrievedDish.Id dish.Id "should be equal"

        multipleTestCase "add a dish and retrieve it,  async - OK" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
        
            let dish = Dish(Guid.NewGuid(), "test", [])
            let addDish = 
                pubSystem.AddDishAsync dish
                |> Async.AwaitTask
                |> Async.RunSynchronously
            Expect.isOk addDish "should be ok"
            Thread.Sleep delay
            let retrievedDish = pubSystem.GetAllDishes()
            Expect.isOk retrievedDish "should be ok"
            let result = retrievedDish.OkValue
            Expect.equal (result |> List.length) 1 "should be equal"
            let retrievedDish = result |> List.head
            Expect.equal retrievedDish.Id dish.Id "should be equal"

        multipleTestCase "add many dishes and retrieve them, async - Ok " storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
            
            let dishes = [|Dish(Guid.NewGuid(), "test1", []); Dish(Guid.NewGuid(), "test2", [])|]
            let addDishes = 
                pubSystem.AddManyDishesAsync dishes
                |> Async.AwaitTask
                |> Async.RunSynchronously
            Expect.isOk addDishes "should be ok"
            Thread.Sleep delay
            let retrievedDishes = pubSystem.GetAllDishes()
            Expect.isOk retrievedDishes "should be ok"
            let result = retrievedDishes.OkValue
            Expect.equal (result |> List.length) 2 "should be equal"
            let retrievedDishes = result |> List.head
            Expect.isTrue (dishes |> Array.exists (fun d -> d.Id = retrievedDishes.Id)) "should be equal"
        
        multipleTestCase "add an ingredient and check that it does exist - OK" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
        
            let guid = Guid.NewGuid()
            let addIngredient = pubSystem.AddIngredient (guid, "testIngredient")
        
            Thread.Sleep delay
            let retrievedIngredients = pubSystem.GetAllIngredients()
            Expect.isOk retrievedIngredients "should be ok"
            let retrievedIngredients' = retrievedIngredients.OkValue
            Expect.equal 1 retrievedIngredients'.Length "should be equal"
            let ingredient = retrievedIngredients'.[0]
            Expect.equal ingredient.Name "testIngredient" "should be equal"
            Expect.equal ingredient.Id guid "should be equal"
        
        multipleTestCase "add an ingredient and add a type to it - OK" storages <| fun (pubSystem, eventStore, _,  delay, _) ->
            setUp ()
        
            let guid = Guid.NewGuid()
            let addIngredient = pubSystem.AddIngredient (guid, "testIngredient")
            Expect.isOk addIngredient "should be ok"
        
            let addTypeToIngredient = pubSystem.AddTypeToIngredient (guid, IngredientType.Meat)
            Expect.isOk addTypeToIngredient "should be ok"
        
            Thread.Sleep delay
            let retrievedIngredients = pubSystem.GetAllIngredients()
            Expect.isOk retrievedIngredients "should be ok"
            let retrievedIngredients' = retrievedIngredients.OkValue
            Expect.equal retrievedIngredients'.Length 1 "should be equal"
            let ingredient = retrievedIngredients'.[0]
            Expect.equal ingredient.Name "testIngredient" "should be equal"
            Expect.equal ingredient.Id guid "should be equal"
            Expect.equal ingredient.IngredientTypes.Length 1 "should be equal"

        multipleTestCase "add an ingredient and add a type to it, async - OK" storages <| fun (pubSystem, eventStore, _,  delay, _) ->
            setUp ()
        
            let guid = Guid.NewGuid()
            let addIngredient = pubSystem.AddIngredient (guid, "testIngredient")
            Expect.isOk addIngredient "should be ok"
        
            let addTypeToIngredient = 
                pubSystem.AddTypeToIngredientAsync (guid, IngredientType.Meat)
                |> Async.AwaitTask
                |> Async.RunSynchronously
                
            Expect.isOk addTypeToIngredient "should be ok"
        
            Thread.Sleep delay
            let retrievedIngredients = pubSystem.GetAllIngredients()
            Expect.isOk retrievedIngredients "should be ok"
            let retrievedIngredients' = retrievedIngredients.OkValue
            Expect.equal retrievedIngredients'.Length 1 "should be equal"
            let ingredient = retrievedIngredients'.[0]
            Expect.equal ingredient.Name "testIngredient" "should be equal"
            Expect.equal ingredient.Id guid "should be equal"
            Expect.equal ingredient.IngredientTypes.Length 1 "should be equal"
       
        multipleTestCase "sugar can be measured in term of teaspoon" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
            
            let guid = Guid.NewGuid()
            let addIngredient = pubSystem.AddIngredient (guid, "sugar")
            Expect.isOk addIngredient "should be ok"
            let addTypeToIngredient = pubSystem.AddMeasureType (guid, MeasureType.Teaspoons)
            Expect.isOk addTypeToIngredient "should be ok"
            Thread.Sleep delay
            let retrievedIngredients = pubSystem.GetIngredient guid
            Expect.isOk retrievedIngredients "should be ok"
            let retrievedIngredients' = retrievedIngredients.OkValue
            Expect.equal retrievedIngredients'.Id guid "should be equal"
            let measures = retrievedIngredients'.MeasureTypes
            Expect.equal measures.Length 1 "should be equal"

        multipleTestCase "sugar can be measured in term of teaspoon, async" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
            
            let guid = Guid.NewGuid()
            let addIngredient = 
                pubSystem.AddIngredientAsync (guid, "sugar")
                |> Async.AwaitTask
                |> Async.RunSynchronously
            Expect.isOk addIngredient "should be ok"
            let addTypeToIngredient = 
                pubSystem.AddMeasureTypeAsync (guid, MeasureType.Teaspoons)
                |> Async.AwaitTask
                |> Async.RunSynchronously
            Expect.isOk addTypeToIngredient "should be ok"
            Thread.Sleep delay
            let retrievedIngredients = pubSystem.GetIngredient guid
            Expect.isOk retrievedIngredients "should be ok"
            let retrievedIngredients' = retrievedIngredients.OkValue
            Expect.equal retrievedIngredients'.Id guid "should be equal"
            let measures = retrievedIngredients'.MeasureTypes
            Expect.equal measures.Length 1 "should be equal"
        
        multipleTestCase "add and retrieve a new supplier" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
            
            let guid = Guid.NewGuid()
            let supplier = Supplier(guid, "testSupplier", "testAddress@me.com", "123-456-7890")
            let addSupplier = pubSystem.AddSupplier supplier
            
            Thread.Sleep delay
            let suppliers  = pubSystem.GetAllSuppliers ()
            Expect.isOk suppliers "should be ok"
            let suppliers' = suppliers.OkValue
            Expect.equal suppliers'.Length 1 "should be equal"
            
        multipleTestCase "add a dish and retrieve the dishDetails - Ok" storages <| fun (pubSystem, eventStore, _, delay, _) ->
            setUp ()
            let dish = Dish(Guid.NewGuid(), "spaghetti pomodoro", [])
            let addDish = pubSystem.AddDish dish
            Expect.isOk addDish "dish not added"
            Thread.Sleep delay
            let dishDetails = pubSystem.GetDishDetails dish.Id
            Expect.isOk dishDetails "dish details not retrieved"
            
        testCase "Sanitization How-To: Dish stream with corrupted event is healed via DishNoOp" <| fun _ ->
            setUp ()
            let pubSystemPg = PubSystem.PubSystem(pgEventStore, MessageSenders.NoSender, getAggregateStorageFreshStateViewer<IngredientAggregate, IngredientEvents, string> pgEventStore)
            let dish = Dish(Guid.NewGuid(), "pizza margherita", [])
            let addDish = pubSystemPg.AddDish dish
            Expect.isOk addDish "dish added"

            // Inject an invalid/corrupted event directly into dish stream
            let invalidEvent = """{"BadEvent":{"invalid": 123}}"""
            let injectRes = pgEventStore.AddAggregateEventsMd 0 DishAggregate.Version DishAggregate.StorageName dish.Id "test" [invalidEvent]
            Expect.isOk injectRes "Injected raw event"

            // Invalidate cache so viewer is forced to replay from event store
            AggregateCache3.Instance.Clean dish.Id

            // Replay/State retrieval must now FAIL under strict unforgiving evolve
            let viewer = getAggregateStorageFreshStateViewer<DishAggregate, DishEvents, string> pgEventStore
            let stateBefore = viewer dish.Id
            Expect.isError stateBefore "Unforgiving evolve halts on invalid event"

            // Execute Sanitization using DishNoOp
            let sanitizeRes =
                Sharpino.Sanitizer.sanitizeAggregateStream<DishAggregate, DishEvents, string>
                    pgEventStore
                    dish.Id
                    DishNoOp
                    None
            Expect.isOk sanitizeRes "Sanitization should succeed"
            let report = sanitizeRes |> Result.get
            Expect.isFalse report.IsClean "Stream was repaired"
            Expect.equal report.Actions.Length 1 "Exactly 1 corrupted event was patched to DishNoOp"

            // Verify: Dish state now evolves cleanly!
            let stateAfter = viewer dish.Id
            Expect.isOk stateAfter "Dish must evolve cleanly after sanitization"
            let (_, DishAggregate healedDish) = stateAfter |> Result.get
            Expect.equal healedDish.Name "pizza margherita" "Healed dish retains valid state"
    ]
    |> testSequenced
        
  
