namespace Sharpino.Template.Infrastructure

open Sharpino.Template
open Sharpino.Template.Commons
open Sharpino.Template.Models

type ProductAggregate =
    | ProductAggregate of Product

    member this.Value = let (ProductAggregate product) = this in product
    member this.Id = this.Value.ProductId.Value
    static member StorageName = "_Products"
    static member Version = "_01"
    member this.Serialize =
        JsonUtils.serializeJson this.Value
    static member Deserialize (data: string) =
        JsonUtils.DeserializeJson<Product> data
        |> Result.map ProductAggregate
