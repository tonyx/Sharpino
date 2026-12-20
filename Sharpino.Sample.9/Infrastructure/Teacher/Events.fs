namespace Sharpino.Sample._9
open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino.Sample._9.Teacher
open Sharpino.Sample._9.Infrastructure

module TeacherEvents =
    type TeacherEvents =
        | CourseAdded of Guid
        | CourseRemoved of Guid
        | TeacherNoOp
        interface Event<TeacherAggregate> with
            member this.Process (TeacherAggregate x) = 
                match this with
                | CourseAdded id ->
                    x.AddCourse id |> Result.map TeacherAggregate
                | CourseRemoved id ->
                    x.RemoveCourse id |> Result.map TeacherAggregate
                | TeacherNoOp ->
                    Ok (TeacherAggregate x)
        static member Deserialize x =
            jsonPSerializer.Deserialize<TeacherEvents> x
        member this.Serialize =
            jsonPSerializer.Serialize this
