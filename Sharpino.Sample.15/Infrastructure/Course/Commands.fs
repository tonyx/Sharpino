namespace Sharpino.Sample._15

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open System.Text.Json
open System.Text.Json.Serialization

open Sharpino.Sample._15
open Sharpino.Sample._15.Course
open Sharpino.Sample._15.CourseEvents
open Sharpino.Sample._15.Infrastructure

module CourseCommands =
    type CourseCommands =
        | Rename of string
        interface AggregateCommand<CourseAggregate, CourseEvents> with
            member this.Execute (CourseAggregate course) =
                match this with
                | Rename newName ->
                    course.Rename newName
                    |> Result.map (fun s -> (CourseAggregate s, [Renamed newName]))
           
            member this.Undoer = None
