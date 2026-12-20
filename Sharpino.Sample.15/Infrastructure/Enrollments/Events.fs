namespace Sharpino.Sample._15

open Sharpino.Sample._15
open Sharpino.Sample._15.Enrollment
open Sharpino.Sample._15.Infrastructure
open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open System.Text.Json
open System.Text.Json.Serialization
open Sharpino.Sample._15.Commons.Definitions

module EnrollmentEvents =
    type EnrollmentEvents =
        | EnrollmentAdded of Enrollment
        | EnrollmentNoOp

        interface Event<EnrollmentsAggregate> with
            member this.Process (EnrollmentsAggregate enrollments) =
                match this with
                | EnrollmentAdded item -> enrollments.AddEnrollment item |> Result.map EnrollmentsAggregate
                | EnrollmentNoOp -> Ok (EnrollmentsAggregate enrollments)
        
        static member Deserialize (x: string): Result<EnrollmentEvents, string> =
            try
                JsonSerializer.Deserialize<EnrollmentEvents> (x, jsonOptions) |> Ok
            with
                | ex -> Error ex.Message
        
        member this.Serialize =
            JsonSerializer.Serialize (this, jsonOptions)
