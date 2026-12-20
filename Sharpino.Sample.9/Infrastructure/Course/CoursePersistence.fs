namespace Sharpino.Sample._9.Infrastructure

open System
open Sharpino.Commons
open Sharpino.Sample._9.Course

type Curse001 =
    {
        Id: Guid
        Name: string
        Students: List<Guid>
        MaxNumberOfStudents: int
    }
    with
        static member Deserialize x =
            jsonPSerializer.Deserialize<Curse001> x
        member this.Upcast(): Course =
            {   Name = this.Name
                Id = this.Id
                Students = this.Students
                MaxNumberOfStudents = this.MaxNumberOfStudents
                Teachers = []
            }

type CourseAggregate =
    | CourseAggregate of Course

    member this.Value = let (CourseAggregate course) = this in course
    member this.Id = this.Value.Id
    static member Version = "_01"
    static member StorageName = "_course"
    static member Deserialize(x: string): Result<CourseAggregate, string> =
        let firstTry = jsonPSerializer.Deserialize<Course> x
        match firstTry with
        | Ok x -> CourseAggregate x |> Ok
        | Error e ->
            let secondTry = jsonPSerializer.Deserialize<Curse001> x
            match secondTry with
            | Ok x -> x.Upcast() |> CourseAggregate |> Ok
            | Error e1 ->
                Error (e + " " + e1)

    member this.Serialize =
        this.Value
        |> jsonPSerializer.Serialize
