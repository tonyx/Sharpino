namespace Sharpino.Sample._10.Models
open System
open Sharpino
open FsToolkit.ErrorHandling
open Sharpino.Commons
open Sharpino.Core

module Counter =
    type Counter =
        {
            Id: Guid
            Value: int
        }
        with
            static member Initial =
                {
                    Id = Guid.NewGuid()
                    Value = 0
                }
            member this.Increment () =
                { this with Value = this.Value + 1 } |> Ok
            member this.Decrement () =
                { this with Value = this.Value - 1 } |> Ok
            
       
    




