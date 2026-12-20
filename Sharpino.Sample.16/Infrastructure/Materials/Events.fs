namespace sharpino.Template.Models

open Sharpino.Template
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open System.Text.Json
open Sharpino.Core
open Sharpino.Template.Models

type MaterialEvents =
    | Consumed of Quantity
    | Added of Quantity
    | MaterialNoOp
    interface Event<MaterialAggregate> with
        member this.Process (MaterialAggregate state) =
            match this with
            | Consumed quantity -> state.Consume quantity |> Result.map MaterialAggregate
            | Added quantity -> state.Add quantity |> Result.map MaterialAggregate
            | MaterialNoOp -> Ok (MaterialAggregate state)
    
    static member Deserialize (x: string) =
        JsonUtils.DeserializeJson<MaterialEvents> x
    
    member this.Serialize =
        JsonUtils.serializeJson this
