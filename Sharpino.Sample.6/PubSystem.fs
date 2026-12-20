namespace Tonyx.Sharpino.Pub
open System.Threading.Tasks
open Sharpino
open Sharpino.Cache
open Sharpino.EventBroker
open Tonyx.Sharpino.Pub.Commons
open Tonyx.Sharpino.Pub.Supplier
open Tonyx.Sharpino.Pub.Infrastructure

open Sharpino.CommandHandler
open Sharpino.Definitions
open System
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Sharpino.Storage
open Sharpino.Core
open Tonyx.Sharpino.Pub.Details
open Sharpino.Utils
open System

module PubSystem =
    let emptyMessageSender =
        fun queueName ->
            fun message ->
                ValueTask.CompletedTask
    type PubSystem (storage: IEventStore<string>, messageSenders: MessageSenders, aggregateStateViewer : AggregateViewer<IngredientAggregate>) =
            let ingredientStateViewer = getAggregateStorageFreshStateViewer<IngredientAggregate, IngredientEvents, string> storage
            let dishStateViewer = getAggregateStorageFreshStateViewer<DishAggregate, DishEvents, string> storage

            new (storage: IEventStore<string>) =
                PubSystem(storage, MessageSenders.NoSender, getAggregateStorageFreshStateViewer<IngredientAggregate, IngredientEvents, string> storage)
            member this.AddDish (dish: Dish) =
                result {
                    let! result = runInit<DishAggregate, DishEvents, string> storage messageSenders (DishAggregate dish)
                    return result
                }

            member this.AddDishAsync (dish: Dish) =
                taskResult {
                    let! result = runInitAsync<DishAggregate, DishEvents, string> storage messageSenders (DishAggregate dish) None
                    return result
                }

            member this.AddManyDishesAsync (dishes: Dish[]) =
                taskResult {
                    let! result = runMultipleInitAsync<DishAggregate, DishEvents, string> storage messageSenders (dishes |> Array.map DishAggregate) None
                    return result
                }
                
            member this.AddIngredient ( ingredientId: Guid, name: string ) =
                result {
                    let! result = runInit<IngredientAggregate, IngredientEvents, string> storage messageSenders (IngredientAggregate (Ingredient(ingredientId, name, [], [])))
                    return result
                }

            member this.AddIngredientAsync ( ingredientId: Guid, name: string ) =
                taskResult {
                    let! result = runInitAsync<IngredientAggregate, IngredientEvents, string> storage messageSenders (IngredientAggregate (Ingredient(ingredientId, name, [], []))) None
                    return result
                }
                
            member this.AddSupplier ( supplier: Supplier ) =
                result {
                    let! result =
                        runInit<SupplierAggregate, SupplierEvents, string> storage messageSenders (SupplierAggregate supplier)
                    return result
                }
            member this.GetAllSuppliers ()=
                result {
                    let! suppliers =
                            StateView.getAllAggregateStates<SupplierAggregate, SupplierEvents, string> storage
                    return suppliers |>> (snd >> fun (SupplierAggregate s) -> s)
                }
                
            member this.GetAllDishes () =
                result {
                    let! dishes =
                        StateView.getAllAggregateStates<DishAggregate, DishEvents, string> storage
                   
                    let dishes =
                        dishes |>> (snd >> fun (DishAggregate d) -> d)
                        
                    return dishes
                }
           
            member this.GetDishDetails (id: Guid) =
                let detailsBuilder =
                    fun () ->
                        let refresher =
                            fun () ->
                                result {
                                    let! _, DishAggregate dish = dishStateViewer id
                                    let! ingredients =
                                        dish.Ingredients
                                        |> List.traverseResultM (fun id -> this.GetIngredient id)
                                    return dish, ingredients
                                }
                        result
                            {
                                let! course, ingredients = refresher ()
                                return
                                    {
                                        Dish = course
                                        Ingredients = ingredients
                                        Refresher = refresher
                                    } :> RefreshableAsync<_>
                                    ,
                                    id:: (ingredients |> List.map _.Id)
                            }
                let key = DetailsCacheKey.OfType typeof<DishDetails> id
                StateView.getRefreshableDetails<DishDetails> detailsBuilder key
                
            member this.GetIngredient ( guid: Guid ) =
                result {
                    let! _, IngredientAggregate ingredient = ingredientStateViewer guid
                    return ingredient
                }
                
            member this.GetAllIngredients () =
                result {
                    let! ingredients =
                        StateView.getAllAggregateStates<IngredientAggregate, IngredientEvents, string> storage
                    let ingredients =
                        ingredients |>> (snd >> fun (IngredientAggregate i) -> i)
                    
                    return ingredients
                }
                
            member this.AddTypeToIngredient ( guid: Guid, ingredientType: IngredientType ) =
                result {
                    let! ingredient = this.GetIngredient guid
                    let addIngredientType = IngredientCommands.AddIngredientType ingredientType 
                    let! result = runAggregateCommandMd<IngredientAggregate, IngredientEvents, string> guid storage messageSenders "metadata" addIngredientType 
                    return result
                }

            member this.AddTypeToIngredientAsync ( guid: Guid, ingredientType: IngredientType ) =
                taskResult {
                    let! ingredient = this.GetIngredient guid
                    let addIngredientType = IngredientCommands.AddIngredientType ingredientType 
                    let! result = runAggregateCommandMdAsync<IngredientAggregate, IngredientEvents, string> guid storage messageSenders "metadata" addIngredientType None
                    return result
                }
                
            member this.AddMeasureType ( guid: Guid, measureType: MeasureType ) =
                result {
                    let! ingredient = this.GetIngredient guid
                    let addMeasureType = IngredientCommands.AddMeasureType measureType
                    let! result = runAggregateCommandMd<IngredientAggregate, IngredientEvents, string> guid storage messageSenders "metadata" addMeasureType 
                    return result
                }     
            member this.AddMeasureTypeAsync ( guid: Guid, measureType: MeasureType ) =
                taskResult {
                    let! ingredient = this.GetIngredient guid
                    let addMeasureType = IngredientCommands.AddMeasureType measureType
                    let! result = runAggregateCommandMdAsync<IngredientAggregate, IngredientEvents, string> guid storage messageSenders "metadata" addMeasureType None
                    return result
                }     
