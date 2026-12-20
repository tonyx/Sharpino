namespace Sharpino.TransportTycoon.Infrastructure

open Sharpino.Commons
open Sharpino.TransportTycoon.Transporter

type TransporterAggregate =
    | TransporterAggregate of Transporter

    member this.Value = let (TransporterAggregate transporter) = this in transporter
    member this.Id = this.Value.Id
    static member StorageName = "_truck"
    static member Version = "_01"
    static member Deserialize x =
        jsonPSerializer.Deserialize<Transporter> x
        |> Result.map TransporterAggregate
    member this.Serialize =
        jsonPSerializer.Serialize this.Value
