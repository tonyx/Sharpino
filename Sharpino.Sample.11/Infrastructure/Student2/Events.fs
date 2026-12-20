namespace Sharpino.Sample._11

open Sharpino.Sample._11.Student2
open Sharpino.Sample._11.Infrastructure
open Sharpino.Commons
open Sharpino.Core

open Sharpino.Sample._11.Definitions

open System
open System.Text.Json
open System.Text.Json.Serialization
module StudentEvents2 =
    type StudentEvents2 =
        | EnrolledCourse of Guid
        | UnenrolledCourse of Guid
        | AnnotationAdded of string
        | Student2NoOp
        interface Event<Student2Aggregate> with
            member this.Process (Student2Aggregate student) =
                match this with
                | EnrolledCourse id -> student.EnrollCourse id |> Result.map Student2Aggregate
                | UnenrolledCourse id -> student.UnenrollCourse id |> Result.map Student2Aggregate
                | AnnotationAdded note -> student.AddAnnotations note |> Result.map Student2Aggregate
                | Student2NoOp -> Ok (Student2Aggregate student)
       
        static member Deserialize (x: string) =
            try
                JsonSerializer.Deserialize<StudentEvents2> (x, jsonOptions) |> Ok
            with
            | ex ->
                Error (ex.Message)
                
        member this.Serialize =
            JsonSerializer.Serialize (this, jsonOptions)
