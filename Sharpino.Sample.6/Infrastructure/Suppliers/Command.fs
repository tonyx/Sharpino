namespace Tonyx.Sharpino.Pub
open Tonyx.Sharpino.Pub.Supplier
open Tonyx.Sharpino.Pub.Infrastructure
open FSharpPlus
open FsToolkit.ErrorHandling
open Sharpino.Definitions
open Sharpino.Utils
open Sharpino.Core
open System

type SupplierCommands =
    | ChangePhone of string
    | ChangeEmail of string
        interface AggregateCommand<SupplierAggregate, SupplierEvents> with
            member this.Execute (SupplierAggregate x) =
                match this with
                    | ChangePhone phone ->
                        x.ChangePhone phone
                        |> Result.map (fun s -> (SupplierAggregate s, [PhoneChanged phone]))
                    | ChangeEmail email ->
                        x.ChangeEmail email
                        |> Result.map (fun s -> (SupplierAggregate s, [EmailChanged email]))
                
            member this.Undoer = None
