namespace Sharpino.Sample._9
open Sharpino.Sample._9.Course
open Sharpino.Sample._9.Infrastructure
open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino

module CourseEvents =
    type CourseEvents =
        | StudentAdded of Guid
        | StudentRemoved of Guid
        | TeacherAdded of Guid
        | CourseNoOp
        interface Event<CourseAggregate> with
            member this.Process (CourseAggregate course) =
                match this with
                | StudentAdded id -> course.AddStudent id |> Result.map CourseAggregate
                | StudentRemoved id -> course.RemoveStudent id |> Result.map CourseAggregate
                | TeacherAdded id -> course.AddTeacher id |> Result.map CourseAggregate
                | CourseNoOp -> Ok (CourseAggregate course)
       
        static member Deserialize x =
            jsonPSerializer.Deserialize<CourseEvents> x
        member this.Serialize =
            jsonPSerializer.Serialize this
