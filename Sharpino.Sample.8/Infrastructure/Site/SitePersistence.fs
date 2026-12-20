namespace Sharpino.TransportTycoon.Infrastructure

open Sharpino.Commons
open Sharpino.TransportTycoon.Site

type SiteAggregate =
    | SiteAggregate of Site

    member this.Value = let (SiteAggregate site) = this in site
    member this.Id = this.Value.Id
    static member StorageName = "_site"
    static member Version = "_01"
    static member Deserialize x =
        jsonPSerializer.Deserialize<Site> x
        |> Result.map SiteAggregate
    member this.Serialize =
        jsonPSerializer.Serialize this.Value
