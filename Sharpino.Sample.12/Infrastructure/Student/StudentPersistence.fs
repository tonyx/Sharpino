namespace Sharpino.Sample._11.Infrastructure

open System
open Sharpino.Commons
open Sharpino.Sample._11.Student

type StudentAggregate =
    | StudentAggregate of Student

    member this.Value = let (StudentAggregate student) = this in student
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_student"

    static member Deserialize(x: byte[]) =
        binarySerializer.Deserialize<Student> x
        |> Result.map StudentAggregate

    member this.Serialize =
        binarySerializer.Serialize this.Value
