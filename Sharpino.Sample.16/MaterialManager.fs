namespace Sharpino.Template

open System.Threading
open FsToolkit.ErrorHandling
open Sharpino
open Sharpino.Cache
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

type MaterialManager (messageSenders: MessageSenders, eventStore: IEventStore<string>, materialsViewer: AggregateViewer<MaterialAggregate>, productsViewer: AggregateViewer<ProductAggregate>, workOrdersViewer: AggregateViewer<WorkOrderAggregate>) =
    new() =
        let memoryStorage = new MemoryStorage()
        let materialsViewer: AggregateViewer<MaterialAggregate> = getAggregateStorageFreshStateViewer<MaterialAggregate, MaterialEvents, string> memoryStorage
        let productsViewer: AggregateViewer<ProductAggregate> =  getAggregateStorageFreshStateViewer<ProductAggregate, ProductEvents, string> memoryStorage
        let workOrdersViewer: AggregateViewer<WorkOrderAggregate> =  getAggregateStorageFreshStateViewer<WorkOrderAggregate, WorkOrderEvents, string> memoryStorage
        MaterialManager(NoSender, memoryStorage, materialsViewer, productsViewer, workOrdersViewer)
    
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
                    |>> (snd >> fun (MaterialAggregate m) -> m)
            }
            
    member this.AddWorkOrder (workOrder: WorkOrder) =
        result
            {
                let! products =
                    workOrder.WorkingItems |> List.map _.ProductId
                    |> List.traverseResultM (fun id -> productsViewer id.Value |> Result.map (snd >> fun (ProductAggregate p) -> p))
               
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
    member this.AddWorkOrderAsync (workOrder: WorkOrder) =
        taskResult
            {
                let! products =
                    workOrder.WorkingItems |> List.map _.ProductId
                    |> List.traverseResultM (fun id -> productsViewer id.Value |> Result.map (snd >> fun (ProductAggregate p) -> p))
               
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
                
                let result =
                    CommandHandler.runInitAndNAggregateCommandsMdAsync<MaterialAggregate, MaterialEvents, WorkOrderAggregate, string>
                        materialIds
                        eventStore
                        messageSenders
                        (WorkOrderAggregate workOrder)
                        ""
                        consumeCommands
                        None
                return! result

            }
    
    member this.StartWorkingItem (workOrderId: WorkOrderId) (productId: ProductId) =
        WorkOrderCommands.Start productId
        |> runAggregateCommand<WorkOrderAggregate, WorkOrderEvents, string> workOrderId.Value eventStore messageSenders
    
    member this.FailWorkingItem (workOrderId: WorkOrderId) (productId: ProductId) (quantity: Quantity) =
        result
            {
                let! _, ProductAggregate product =
                    productsViewer productId.Value
               
                let! materialsReadds =
                    product.Materials
                    |> List.map (fun (id, q) -> (id, Add q))
                    |> List.traverseResultM (fun (id, cmd) ->
                        preExecuteAggregateCommandMd<MaterialAggregate, MaterialEvents, string>
                            id.Value
                            eventStore
                            MessageSenders.NoSender
                            ""
                            cmd 
                        )
                    
                let! workOrderFail =
                    preExecuteAggregateCommandMd<WorkOrderAggregate, WorkOrderEvents, string>
                        workOrderId.Value
                        eventStore
                        MessageSenders.NoSender
                        ""
                        (WorkOrderCommands.Fail (productId, quantity))
            
                return!    
                    runPreExecutedAggregateCommands
                        (workOrderFail :: materialsReadds)
                        eventStore
                        MessageSenders.NoSender
            }
            
    member this.FailWorkingItemAsync (workOrderId: WorkOrderId) (productId: ProductId) (quantity: Quantity) =
        taskResult
            {
                let! _, ProductAggregate product =
                    productsViewer productId.Value
               
                let! materialsReadds =
                    product.Materials
                    |> List.map (fun (id, q) -> (id, Add q))
                    |> List.traverseTaskResultM (fun (id, cmd) ->
                        preExecuteAggregateCommandMdAsync<MaterialAggregate, MaterialEvents, string>
                            id.Value
                            eventStore
                            MessageSenders.NoSender
                            ""
                            cmd 
                            None
                        )
                    
                let! workOrderFail =
                    preExecuteAggregateCommandMdAsync<WorkOrderAggregate, WorkOrderEvents, string>
                        workOrderId.Value
                        eventStore
                        MessageSenders.NoSender
                        ""
                        (WorkOrderCommands.Fail (productId, quantity))
                        None
            
                return!    
                    runPreExecutedAggregateCommandsAsync
                        (workOrderFail :: materialsReadds)
                        eventStore
                        MessageSenders.NoSender
                        None
            }
    
    member this.CompleteWorkingItem (workOrderId: WorkOrderId) (productId: ProductId) =
        WorkOrderCommands.Complete productId
        |> runAggregateCommand<WorkOrderAggregate, WorkOrderEvents, string> workOrderId.Value eventStore messageSenders 
            
    member this.GetWorkOrder (id: WorkOrderId) =
        workOrdersViewer id.Value |> Result.map (snd >> fun (WorkOrderAggregate w) -> w)
    