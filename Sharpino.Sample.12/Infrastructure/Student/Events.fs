namespace Sharpino.Sample._11

open Sharpino.Sample._11.Student
open Sharpino.Sample._11.Infrastructure
open Sharpino.Commons
open Sharpino.Core

open Sharpino.Sample._11.Definitions

open System
open System.Text.Json
open System.Text.Json.Serialization

module StudentEvents =
    type StudentEvents =
        | CourseAdded of Guid
        | CourseRemoved of Guid
        | StudentNoOp
        interface Event<StudentAggregate> with
            member this.Process (StudentAggregate student) =
                match this with
                | CourseAdded id -> student.AddCourse id |> Result.map StudentAggregate
                | CourseRemoved id -> student.RemoveCourse id |> Result.map StudentAggregate
                | StudentNoOp -> Ok (StudentAggregate student)
       
        static member Deserialize (x: byte[]) =
            binarySerializer.Deserialize<StudentEvents> x
                
        member this.Serialize =
            binarySerializer.Serialize this
