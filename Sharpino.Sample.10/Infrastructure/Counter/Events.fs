namespace Sharpino.Sample._10.Models
open System
open Sharpino
open FsToolkit.ErrorHandling
open Sharpino.Commons
open Sharpino.Core
open Sharpino.Sample._10.Models.Counter
open Sharpino.Sample._10.Infrastructure

module Events =
    type CounterEvents =
        | Incremented
        | Decremented
        | CounterNoOp
        
        interface Event<CounterAggregate> with
            member this.Process (CounterAggregate counter) =
                match this with
                | Incremented -> counter.Increment () |> Result.map CounterAggregate
                | Decremented -> counter.Decrement () |> Result.map CounterAggregate
                | CounterNoOp -> Ok (CounterAggregate counter)
                
        static member Deserialize x =
            binarySerializer.Deserialize<CounterEvents> x
            
        member this.Serialize =
            binarySerializer.Serialize this
