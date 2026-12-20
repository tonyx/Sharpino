namespace Tonyx.SeatsBooking.Infrastructure

open Sharpino.Commons
open Tonyx.SeatsBooking.SeatRow

type SeatsRowAggregate =
    | SeatsRowAggregate of SeatsRow

    member this.Value = let (SeatsRowAggregate row) = this in row
    member this.Id = this.Value.Id
    member this.Serialize =
        this.Value
        |> jsonPSerializer.Serialize

    static member Deserialize (json: string) =
        jsonPSerializer.Deserialize<SeatsRow> json
        |> Result.map SeatsRowAggregate

    static member Version = "_01"

    static member StorageName = "_seatrow"
