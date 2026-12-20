namespace ShoppingCart

open Sharpino.EventBroker
open Sharpino.StateView
open ShoppingCart.Good
open ShoppingCart.GoodEvents
open ShoppingCart.GoodsContainer
open ShoppingCart.GoodsContainerEvents
open ShoppingCart.GoodsContainerCommands
open ShoppingCart.Cart
open ShoppingCart.CartEvents
open ShoppingCart.Infrastructure

open System
open Sharpino
open Sharpino.Storage
open Sharpino.Core
open FSharpPlus
open FsToolkit.ErrorHandling

module Supermarket =
    open Sharpino.CommandHandler
    let legacyBroker: IEventBroker<_> =
        {  notify = None
           notifyAggregate = None }
    
    let emptyMessageSender =
        fun version name aggregateId eventId events -> Result.Ok ()

    type Supermarket (eventStore: IEventStore<'F>, eventBroker: MessageSenders, goodsContainerViewer:StateViewer<GoodsContainerContext>, goodsViewer:AggregateViewer<GoodAggregate>, cartViewer:AggregateViewer<CartAggregate> ) =
        new (eventStore: IEventStore<'F>, eventBroker: MessageSenders) =
            let goodsContainerViewer:StateViewer<GoodsContainerContext> = getStorageFreshStateViewer<GoodsContainerContext, GoodsContainerEvents, string> eventStore
            let goodsViewer:AggregateViewer<GoodAggregate> = getAggregateStorageFreshStateViewer<GoodAggregate, GoodEvents, string> eventStore
            let cartViewer:AggregateViewer<CartAggregate> = getAggregateStorageFreshStateViewer<CartAggregate, CartEvents, string> eventStore
            Supermarket (eventStore, eventBroker, goodsContainerViewer, goodsViewer, cartViewer)

        member this.GoodRefs = 
            result {
                let! (_, GoodsContainerContext state) = goodsContainerViewer ()
                return state.GoodRefs
            }
        member this.CartRefs =
            result {
                let! (_, GoodsContainerContext state) = goodsContainerViewer ()
                return state.CartRefs
            }

        member this.GetGoodsQuantity (goodId: Guid) = 
            result {
                let! (_, GoodAggregate state) = goodsViewer goodId
                return state.Quantity
            }

        member this.AddQuantity (goodId: Guid, quantity: int) = 
            result {
                let! (_, GoodAggregate state) = goodsViewer goodId
                let command = GoodCommands.AddQuantity  quantity
                return! 
                    command 
                    |> runAggregateCommand<GoodAggregate, GoodEvents, string> goodId eventStore eventBroker
            }
        
        member this.SetPrice (goodId: Guid, price: decimal) = 
            result {
                let! (_, GoodAggregate state) = goodsViewer goodId
                let command = GoodCommands.ChangePrice  price
                return! 
                    command 
                    |> runAggregateCommand<GoodAggregate, GoodEvents, string> goodId eventStore eventBroker
            }
            
        member this.Goods=
            result {
                let! goods =
                    getAllAggregateStates<GoodAggregate, GoodEvents, 'F>
                        eventStore

                return goods |>> (snd >> fun (GoodAggregate g) -> g)
            }
        
        member this.AddGood (good: Good)     =
            result
                {
                    let! existingGoods =
                        getAllFilteredAggregateStates<GoodAggregate, GoodEvents, 'F>
                            (fun (GoodAggregate g) -> g.Name = good.Name)
                            eventStore
                    let! existsWithTheSameName =
                        existingGoods
                        |> List.length = 0
                        |> Result.ofBool "Good already in items list"
                        
                    let! shoultNotExits =
                        StateView.getAggregateFreshState<GoodAggregate, GoodEvents, 'F> good.Id eventStore
                        |> Result.toOption
                        |> Option.isNone
                        |> Result.ofBool "Good already in items list"
                        
                    let! goodAdded =
                        GoodAggregate good
                        |> runInit<GoodAggregate, GoodEvents,'F> eventStore eventBroker
                    return ()     
                }
       
        member this.RetrieveGoodBypassingContainer (id: Guid)    =     
            result {
                let! (_, GoodAggregate state) = goodsViewer id
                return state
            }

        member this.RemoveGood (id: Guid) = 
            result {
                let! (_, GoodAggregate good) = goodsViewer id
                return! 
                    runDelete<GoodAggregate, GoodEvents, string> eventStore eventBroker id (fun _ -> true)
            }

        member this.AddCart (cart: Cart) = 
            result {
                return! 
                    CartAggregate cart
                    |> runInit<CartAggregate, CartEvents,'F> eventStore eventBroker
            }

        member this.GetCart (cartRef: Guid) = 
            result {
                let! (_, CartAggregate state) = cartViewer cartRef
                return state
            }

        member this.AddGoodToCart (cartId: Guid, goodId: Guid, quantity: int) =
            result {
                let removeQuantity: AggregateCommand<GoodAggregate, GoodEvents> = GoodCommands.RemoveQuantity quantity
                let addGood: AggregateCommand<CartAggregate, CartEvents> = CartCommands.AddGood (goodId, quantity) 
                return! 
                    runTwoNAggregateCommands 
                        [goodId]
                        [cartId] 
                        eventStore 
                        eventBroker 
                        [removeQuantity] 
                        [addGood] 
            }

        member this.AddGoodsToCart (cartId: Guid, goods: (Guid * int) list) =
            result {
                let commands = 
                    goods
                    |> List.map (fun (goodId, quantity) -> 
                        let removeSomeQuantity: AggregateCommand<GoodAggregate, GoodEvents> = GoodCommands.RemoveQuantity quantity
                        let addGood: AggregateCommand<CartAggregate, CartEvents> = CartCommands.AddGood (goodId, quantity) 
                        (removeSomeQuantity, addGood)
                    )
                let goodIds = goods |>> fst
                let removeFromMarket = commands |>> fst
                let addToCart = commands |>> snd
                let size = goods.Length

                let cartids =
                    [1..size] |>> (fun _ -> cartId)
                
                return!
                    forceRunTwoNAggregateCommands 
                        goodIds
                        cartids
                        eventStore 
                        eventBroker 
                        removeFromMarket
                        addToCart
            } 

        member this.AddGoodsToCart2 (cartId: Guid, goods: (Guid * int) list) = 
            taskResult
                {
                    let removeCommands: List<AggregateCommand<GoodAggregate, GoodEvents>> =
                        goods
                        |> List.map (fun (goodId, quantity) ->  GoodCommands.RemoveQuantity quantity)
                    let cartCommand =
                        CartCommands.AddGoods goods

                    let goodIds = 
                        goods
                        |> List.map fst
                    
                    let! result =
                        forceRunTwoNAggregateCommandsMdAsync
                            goodIds
                            [cartId]
                            eventStore
                            eventBroker
                            ""
                            removeCommands
                            [cartCommand]
                            None
                    return result
                }

        member this.AddGoodsToCartAsync (cartId: Guid, goods: (Guid * int) list) =
            taskResult {
                let commands = 
                    goods
                    |> List.map (fun (goodId, quantity) -> 
                        let removeSomeQuantity: AggregateCommand<GoodAggregate, GoodEvents> = GoodCommands.RemoveQuantity quantity
                        let addGood: AggregateCommand<CartAggregate, CartEvents> = CartCommands.AddGood (goodId, quantity) 
                        (removeSomeQuantity, addGood)
                    )
                let goodIds = goods |>> fst
                let removeFromMarket = commands |>> fst
                let addToCart = commands |>> snd
                let size = goods.Length

                let cartids =
                    [1..size] |>> (fun _ -> cartId)
                
                return!
                    forceRunTwoNAggregateCommandsMdAsync
                        goodIds
                        cartids
                        eventStore 
                        eventBroker 
                        ""
                        removeFromMarket
                        addToCart
                        None
            } 



  