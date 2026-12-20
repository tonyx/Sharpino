namespace Sharpino.Sample._15.Infrastructure

open System.Text.Json
open Sharpino
open Sharpino.Sample._15.Commons.Definitions
open Sharpino.Sample._15.Enrollment

type EnrollmentsAggregate =
    | EnrollmentsAggregate of Enrollments

    member this.Value = let (EnrollmentsAggregate enrollments) = this in enrollments
    member this.Id = this.Value.EnrollmentId.Id
    static member Version = "_01"
    static member StorageName = "_Enrollments"

    static member Deserialize (x: string): Result<EnrollmentsAggregate, string> =
        try
            JsonSerializer.Deserialize<Enrollments> (x, jsonOptions)
            |> EnrollmentsAggregate
            |> Ok
        with
            | ex -> Error ex.Message

    member this.Serialize =
        JsonSerializer.Serialize (this.Value, jsonOptions)
