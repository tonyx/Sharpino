namespace Sharpino.Template.Infrastructure

open Sharpino.Template
open Sharpino.Template.Commons
open Sharpino.Template.Models

type MaterialAggregate =
    | MaterialAggregate of Material

    member this.Value = let (MaterialAggregate material) = this in material
    member this.Id = this.Value.MaterialId.Value
    static member StorageName = "_Materials"
    static member Version = "_01"
    member this.Serialize =
        JsonUtils.serializeJson this.Value
    static member Deserialize (data: string) =
        JsonUtils.DeserializeJson<Material> data
        |> Result.map MaterialAggregate
