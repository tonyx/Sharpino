namespace Sharpino.Template

open System.Threading
open FsToolkit.ErrorHandling
open Sharpino
open Sharpino.Cache
open DotNetEnv
open FSharpPlus.Operators
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.Storage

open Sharpino.Template.Models
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.MemoryStorage

open FsToolkit.ErrorHandling
open System
open sharpino.Template.Models

module Manager =
    Env.Load() |> ignore
    let password = Environment.GetEnvironmentVariable("password")
    let userId = Environment.GetEnvironmentVariable("userId")
    let port = Environment.GetEnvironmentVariable("port")
    let database = Environment.GetEnvironmentVariable("database")
    let connection =
        "Host=127.0.0.1;" +
        $"Port={port};" +
        $"Database={database};" +
        $"User Id={userId};" +
        $"Password={password}"
        
    let pgEventStore = PgStorage.PgEventStore connection
    
    type MaterialManager (messageSenders: MessageSenders, eventStore: IEventStore<string>, materialsViewer: AggregateViewer<MaterialAggregate>, productsViewer: AggregateViewer<ProductAggregate>, workOrdersViewer: AggregateViewer<WorkOrderAggregate>) =
        new() =
            let materialsViewer: AggregateViewer<MaterialAggregate> = getAggregateStorageFreshStateViewer<MaterialAggregate, MaterialEvents, string> pgEventStore
            let productsViewer: AggregateViewer<ProductAggregate> =  getAggregateStorageFreshStateViewer<ProductAggregate, ProductEvents, string> pgEventStore
            let workOrdersViewer: AggregateViewer<WorkOrderAggregate> =  getAggregateStorageFreshStateViewer<WorkOrderAggregate, WorkOrderEvents, string> pgEventStore
            MaterialManager(NoSender, pgEventStore, materialsViewer, productsViewer, workOrdersViewer)
        
        member this.AddMaterial (material: Material) =
            result
                {
                    return!
                        MaterialAggregate material
                        |> runInit<MaterialAggregate, MaterialEvents, string> eventStore  messageSenders 
                }
        member this.AddProduct (product: Product) =
            result
                {
                    let! materialExists =
                        product.Materials
                        |>> fst
                        |> List.traverseResultM (fun id -> materialsViewer id.Value)
                    return!
                        ProductAggregate product
                        |> runInit<ProductAggregate, ProductEvents, string> eventStore  messageSenders 
                }

        member this.Consume (id: MaterialId, quantity: Quantity) =
            result
                {
                    return!  
                        Consume quantity
                        |> runAggregateCommand<MaterialAggregate, MaterialEvents, string> id.Value eventStore messageSenders
                }
        
        member this.AddQuantity (id: MaterialId, quantity: Quantity) =
            result
                {
                    return! 
                        Add quantity
                        |> runAggregateCommand<MaterialAggregate, MaterialEvents, string> id.Value eventStore messageSenders 
                }
        
        member this.GetMaterial (id: MaterialId) =
            result
                {
                    let! _, MaterialAggregate result = materialsViewer id.Value
                    return result
                }

        member this.GetMaterialsAsync (?ct: CancellationToken) =
            taskResult
                {
                    let ct = defaultArg ct CancellationToken.None
                    let! materials = StateView.getAggregateStatesInATimeIntervalAsync<MaterialAggregate, MaterialEvents, string> eventStore DateTime.MinValue DateTime.MaxValue  (ct |> Some)
                    return 
                        materials
                        |> List.map (fun (_, MaterialAggregate m) -> m)
                }
                
        member this.AddWorkOrder (workOrder: WorkOrder) =
            result
                {
                    let! products =
                        workOrder.WorkingItems |> List.map _.ProductId
                        |> List.traverseResultM (fun id -> productsViewer id.Value |> Result.map (fun (_, ProductAggregate p) -> p))
                   
                    let materialIdsWithConsumeCommands =
                        let materialsWithQuantities =
                            products
                            |>> fun x ->
                                x.Materials
                                |>> 
                                    fun (id, q) ->
                                        id, (Quantity.New (q.Value * workOrder.GetQuantityPerProduct x.ProductId)).OkValue
                            |> List.concat
                        
                        materialsWithQuantities
                        |> List.groupBy fst
                        |> List.map
                           (fun (id, quantities) ->
                                id, List.sumBy
                                    (fun x -> x |> snd|> fun (x: Quantity) -> x.Value) quantities)
                        |>> fun (id, quantity) -> (id.Value, Consume (Quantity.New quantity |> Result.get))
                        
                    let materialIds = materialIdsWithConsumeCommands |>> fst
                    let consumeCommands: List<AggregateCommand<MaterialAggregate, MaterialEvents>> =
                        materialIdsWithConsumeCommands
                        |>> (snd >> fun x -> x :> AggregateCommand<MaterialAggregate, MaterialEvents>)
                    
                    return!
                        CommandHandler.runInitAndNAggregateCommandsMd<MaterialAggregate, MaterialEvents, WorkOrderAggregate, string>
                            materialIds
                            eventStore
                            messageSenders
                            (WorkOrderAggregate workOrder)
                            ""
                            consumeCommands
                }
        
        member this.StartWorkingItem (workOrderId: WorkOrderId) (productId: ProductId) =
            WorkOrderCommands.Start productId
            |> runAggregateCommand<WorkOrderAggregate, WorkOrderEvents, string> workOrderId.Value eventStore messageSenders
        
        member this.FailWorkingItem (workOrderId: WorkOrderId) (productId: ProductId) (quantity: Quantity) =
            result
                {
                    let workOrderCommandFail =
                        (WorkOrderCommands.Fail (productId, quantity))
                   
                    return! 
                        workOrderCommandFail
                        |> runAggregateCommand<WorkOrderAggregate, WorkOrderEvents, string> workOrderId.Value eventStore messageSenders
                }
                
        
        member this.CompleteWorkingItem (workOrderId: WorkOrderId) (productId: ProductId) =
            WorkOrderCommands.Complete productId
            |> runAggregateCommand<WorkOrderAggregate, WorkOrderEvents, string> workOrderId.Value eventStore messageSenders 
                
        member this.GetWorkOrder (id: WorkOrderId) =
            workOrdersViewer id.Value |> Result.map (fun (_, WorkOrderAggregate w) -> w)
    