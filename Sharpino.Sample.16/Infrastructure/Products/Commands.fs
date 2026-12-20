namespace Sharpino.Template.Models

open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.Core
open System.Text.Json
open FsToolkit.ErrorHandling
open System

    
type ProductCommands =
    interface AggregateCommand<ProductAggregate, ProductEvents> with
        member this.Execute item =
            failwith "not implemented"
        member this.Undoer = None    
