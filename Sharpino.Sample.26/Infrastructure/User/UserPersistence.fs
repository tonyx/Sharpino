namespace Sharpino.Template.Infrastructure

open System.Text.Json
open Sharpino.Template.Commons
open Sharpino.Template.Models

type UserAggregate =
    | UserAggregate of User

    member this.Value = let (UserAggregate user) = this in user
    member this.Id = this.Value.UserId.Value
    static member StorageName = "_User"
    static member Version = "_01"
    member this.Serialize =
        (this.Value, jsonOptions) |> JsonSerializer.Serialize
    static member Deserialize (data: string) =
        try
            JsonSerializer.Deserialize<User>(data, jsonOptions)
            |> UserAggregate
            |> Ok
        with ex -> Error ex.Message
