namespace Sharpino.Sample._10.Models

open Sharpino.Commons
open Sharpino.Core
open Sharpino.Sample._10.Models.Counter
open Sharpino.Sample._10.Models.Events
open Sharpino.Sample._10.Infrastructure

module Commands =

    type CounterCommands =
        | Increment
        | Decrement
        
        interface AggregateCommand<CounterAggregate, CounterEvents> with
            member this.Execute (CounterAggregate counter) =
                match this with
                | Increment ->
                    counter.Increment ()
                    |> Result.map (fun s -> (CounterAggregate s, [Incremented]))
                | Decrement ->
                    counter.Decrement ()
                    |> Result.map (fun s -> (CounterAggregate s, [Decremented]))
            member this.Undoer =
                None
