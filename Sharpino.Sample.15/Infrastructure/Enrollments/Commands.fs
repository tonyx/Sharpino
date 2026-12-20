namespace Sharpino.Sample._15

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open System.Text.Json
open System.Text.Json.Serialization

open Sharpino.Sample._15
open Sharpino.Sample._15.Enrollment
open Sharpino.Sample._15.EnrollmentEvents
open Sharpino.Sample._15.Infrastructure

module EnrollmentCommands =
    type EnrollmentCommands =
        | AddEnrollment of Enrollment

        interface AggregateCommand<EnrollmentsAggregate, EnrollmentEvents> with
            member this.Execute (EnrollmentsAggregate enrollments) =
                match this with
                | AddEnrollment item ->
                    enrollments.AddEnrollment item
                    |> Result.map (fun s -> (EnrollmentsAggregate s, [EnrollmentAdded item]))
           
            member this.Undoer = None
