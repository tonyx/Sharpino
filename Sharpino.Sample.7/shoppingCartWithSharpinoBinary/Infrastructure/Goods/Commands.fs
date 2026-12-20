namespace ShoppingCartBinary
open ShoppingCartBinary.Good
open ShoppingCartBinary.GoodEvents
open ShoppingCartBinary.Infrastructure
open Sharpino.Core
open Sharpino
open FsToolkit.ErrorHandling

module GoodCommands =
    type GoodCommands =
        | ChangePrice of decimal
        | AddQuantity of int
        | RemoveQuantity of int
            interface AggregateCommand<GoodAggregate, GoodEvents> with
                member this.Execute (GoodAggregate good) =
                    match this with
                    | ChangePrice price -> 
                        good.SetPrice price
                        |> Result.map (fun s -> (GoodAggregate s, [PriceChanged price]))
                    | AddQuantity quantity ->
                        good.AddQuantity quantity
                        |> Result.map (fun s -> (GoodAggregate s, [QuantityAdded quantity]))
                    | RemoveQuantity quantity ->
                        good.RemoveQuantity quantity
                        |> Result.map (fun s -> (GoodAggregate s, [QuantityRemoved quantity]))
                member this.Undoer = 
                    match this with
                    | ChangePrice _ -> 
                        Some 
                            (fun (GoodAggregate good) (viewer: AggregateViewer<GoodAggregate>) ->
                                result {
                                    let! (i, GoodAggregate state) = viewer (good.Id) 
                                    let oldPrice = state.Price
                                    return
                                        fun () ->
                                            result {
                                                let! (j, GoodAggregate state) = viewer (good.Id)
                                                let! isGreater = 
                                                    (j >= i)
                                                    |> Result.ofBool (sprintf "execution undo state '%d' must be after the undo command state '%d'" j i)
                                                let result =
                                                    state.SetPrice oldPrice 
                                                    |> Result.map (fun s -> GoodAggregate s, [PriceChanged oldPrice])
                                                return! result
                                            }
                                    }
                            )
                    | AddQuantity x -> 
                        Some 
                            (fun (GoodAggregate good) (viewer: AggregateViewer<GoodAggregate>) ->
                                result {
                                    let! (i, _) = viewer (good.Id) 
                                    return
                                        fun () ->
                                            result {
                                                let! (j, GoodAggregate state) = viewer (good.Id)
                                                let! isGreater = 
                                                    (j >= i)
                                                    |> Result.ofBool (sprintf "execution undo command state '%d' must be after the undo command state '%d'" j i)
                                                let result =
                                                    state.RemoveQuantity x
                                                    |> Result.map (fun s -> GoodAggregate s, [QuantityRemoved x])
                                                return! result
                                            }
                                    }

                            )
                    | RemoveQuantity x ->
                        Some 
                            (fun (GoodAggregate good) (viewer: AggregateViewer<GoodAggregate>) ->
                                result {
                                    let! (i, _) = viewer (good.Id) 
                                    return
                                        fun () ->
                                            result {
                                                let! (j, GoodAggregate state) = viewer (good.Id)
                                                let! isGreater = 
                                                    (j >= i)
                                                    |> Result.ofBool (sprintf "execution undo command state '%d' must be after the undo command state '%d'" j i)
                                                let result =
                                                    state.AddQuantity x
                                                    |> Result.map (fun s -> GoodAggregate s, [QuantityAdded x])
                                                return! result
                                            }
                                    }
                            )
