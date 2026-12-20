namespace Sharpino.Sample._9.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._9.Student

type StudentAggregate =
    | StudentAggregate of Student

    member this.Value = let (StudentAggregate student) = this in student
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_student"

    static member Deserialize(x: string) =
        jsonPSerializer.Deserialize<Student> x
        |> Result.map StudentAggregate

    member this.Serialize =
        this.Value
        |> jsonPSerializer.Serialize
