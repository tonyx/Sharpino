namespace Sharpino.Sample._9.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._9.Reservation

type ReservationAggregate =
    | ReservationAggregate of Reservation

    member this.Value = let (ReservationAggregate reservation) = this in reservation
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_reservations"
    member this.Serialize =
        this.Value
        |> jsonPSerializer.Serialize
    static member Deserialize x =
        jsonPSerializer.Deserialize<Reservation> x
        |> Result.map ReservationAggregate
