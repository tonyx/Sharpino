namespace Sharpino.Sample._9
open Sharpino.Commons
open Sharpino.Sample._9.Student
open Sharpino.Sample._9.Infrastructure
open System
open Sharpino.Core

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
       
        static member Deserialize x =
            jsonPSerializer.Deserialize<StudentEvents> x
        member this.Serialize =
            jsonPSerializer.Serialize this
