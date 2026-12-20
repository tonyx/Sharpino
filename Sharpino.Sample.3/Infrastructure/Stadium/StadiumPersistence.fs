namespace Tonyx.SeatsBooking.Infrastructure

open Sharpino.Commons
open Tonyx.SeatsBooking.Stadium

type StadiumAggregate =
    | StadiumAggregate of Stadium

    member this.Value = let (StadiumAggregate stadium) = this in stadium
    member this.Id =
        UniqueStadiumId
    static member StorageName =
        "_stadium"
    static member Version =
        "_01"
    static member SnapshotsInterval =
        15
    static member Deserialize (json: string) =
        jsonPSerializer.Deserialize<Stadium> json
        |> Result.map StadiumAggregate
    member this.Serialize =
        this.Value |> jsonPSerializer.Serialize
