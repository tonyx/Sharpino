namespace Sharpino.Sample._15

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open System.Text.Json
open System.Text.Json.Serialization

open Sharpino.Sample._15
open Sharpino.Sample._15.Student
open Sharpino.Sample._15.StudentEvents
open Sharpino.Sample._15.Infrastructure

module StudentCommands =
    type StudentCommands =
        | Rename of string
        interface AggregateCommand<StudentAggregate, StudentEvents> with
            member this.Execute (StudentAggregate student) =
                match this with
                | Rename newName ->
                    student.Rename newName
                    |> Result.map (fun s -> (StudentAggregate s, [Renamed newName]))
           
            member this.Undoer = None
