namespace Sharpino.Sample._10.Models

open System
open FsToolkit.ErrorHandling
open Sharpino.Commons
open Sharpino.Core

module Account =
    type Account = {
        Id: Guid
        Name: string
        Amount: int
    }
    with
        static member
            MkAccount (name: string, amount: int) =
                {
                    Id = Guid.NewGuid()
                    Name = name
                    Amount = amount
                }
        member this.AddAmount (amount: int) =
            result {
                return { this with Amount = this.Amount + amount }
            }
        member this.RemoveAmount (amount: int) =
            result {
                return { this with Amount = this.Amount - amount }
            }
        
