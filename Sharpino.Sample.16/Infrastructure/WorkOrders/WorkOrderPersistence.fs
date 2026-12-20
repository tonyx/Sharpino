namespace Sharpino.Template.Infrastructure

open System.Text.Json
open Sharpino.Template.Commons
open sharpino.Template.Models

type WorkOrderAggregate =
    | WorkOrderAggregate of WorkOrder

    member this.Value = let (WorkOrderAggregate workOrder) = this in workOrder
    member this.Id = this.Value.WorkOrderId.Value
    static member StorageName = "_WorkOrders"
    static member Version = "_01"
    member this.Serialize =
        (this.Value, jsonOptions) |> JsonSerializer.Serialize
    static member Deserialize (data: string) =
        try
            JsonSerializer.Deserialize<WorkOrder>(data, jsonOptions)
            |> WorkOrderAggregate
            |> Ok
        with ex -> Error ex.Message
