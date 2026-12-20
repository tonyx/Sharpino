namespace sharpino.Template.Models
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open System.Text.Json
open Sharpino.Core

type WorkOrderEvents =
    | Started of ProductId
    | Completed of ProductId
    | Failed of ProductId * Quantity
    | WorkOrderNoOp
    
    interface Event<WorkOrderAggregate> with
        member this.Process (WorkOrderAggregate state) =
            match this with
            | Started productId ->
                state.Start productId |> Result.map WorkOrderAggregate
            | Completed productId ->
                state.Complete productId |> Result.map WorkOrderAggregate
            | Failed (productId, quantity) ->
                state.Fail productId quantity |> Result.map WorkOrderAggregate
            | WorkOrderNoOp ->
                Ok (WorkOrderAggregate state)
                
    static member Deserialize (data: string) =
        try
            JsonSerializer.Deserialize<WorkOrderEvents> (data, jsonOptions) |> Ok
        with
            | ex -> Error ex.Message
    
    member this.Serialize =
        (this, jsonOptions) |> JsonSerializer.Serialize
