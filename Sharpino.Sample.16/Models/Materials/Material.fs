namespace Sharpino.Template.Models

open Sharpino.Template
open Sharpino.Template.Commons
open Sharpino.Core
open System.Text.Json
open FsToolkit.ErrorHandling
open System

    type Material =
        {
            MaterialId: MaterialId
            Name: string
            Availability: Quantity
        }
        static member New (name: string) (quantity: Quantity) =
            {
                MaterialId = MaterialId.New
                Name = name
                Availability = quantity
            }
            
        member this.Consume (quantity: Quantity) =
            result
                {
                    let! newQuantity = this.Availability.Subtract quantity
                    return { this with Availability = newQuantity }
                }
                
        member this.Add (quantity: Quantity) =
            result
                {
                    return { this with Availability = this.Availability.Add quantity }
                }
        