namespace Sharpino.Sample._9.Infrastructure

open Sharpino.Commons
open Sharpino.Sample._9.Teacher

type TeacherAggregate =
    | TeacherAggregate of Teacher

    member this.Value = let (TeacherAggregate teacher) = this in teacher
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_teacher"

    static member Deserialize (json: string) =
        json
        |> jsonPSerializer.Deserialize<Teacher>
        |> Result.map TeacherAggregate

    member this.Serialize =
        this.Value
        |> jsonPSerializer.Serialize
