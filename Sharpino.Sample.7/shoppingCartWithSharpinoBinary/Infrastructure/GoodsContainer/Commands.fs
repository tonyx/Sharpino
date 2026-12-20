namespace ShoppingCartBinary
open System
open Sharpino
open Sharpino.Core
open FsToolkit.ErrorHandling
open ShoppingCartBinary.GoodsContainer
open ShoppingCartBinary.GoodsContainerEvents
open ShoppingCartBinary.Infrastructure

module GoodsContainerCommands =
    type GoodsContainerCommands =
        | AddGood of Guid
        | RemoveGood of Guid
        | AddCart of Guid
            interface Command<GoodsContainerContext, GoodsContainerEvents> with
                member this.Execute (GoodsContainerContext goodsContainer) =
                    match this with
                    | AddGood goodRef -> 
                        goodsContainer.AddGood goodRef
                        |> Result.map (fun s -> (GoodsContainerContext s, [GoodAdded goodRef]))
                    | RemoveGood goodRef ->
                        goodsContainer.RemoveGood goodRef
                        |> Result.map (fun s -> (GoodsContainerContext s, [GoodRemoved goodRef]))
                    | AddCart cartRef ->
                        goodsContainer.AddCart cartRef
                        |> Result.map (fun s -> (GoodsContainerContext s, [CartAdded cartRef]))
                member this.Undoer = 
                    match this with
                    | AddGood goodRef -> 
                        Some 
                            (fun (GoodsContainerContext goodsContainer) (viewer: StateViewer<GoodsContainerContext>) ->
                                result {
                                    let! (i, _) = viewer ()
                                    return
                                        fun () ->
                                            result {
                                                let! (j, GoodsContainerContext state) = viewer ()
                                                let! isGreater = 
                                                    (j >= i)
                                                    |> Result.ofBool (sprintf "execution undo state '%d' must be after the undo command state '%d'" j i)
                                                let result =
                                                    state.RemoveGood goodRef
                                                    |> Result.map (fun _ -> [GoodRemoved goodRef])
                                                return! result
                                            }
                                    }
                            )
                    | _ -> None
