namespace Sharpino.Sample._15

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open FsToolkit.ErrorHandling
open System.Text.Json
open Sharpino.Sample._15.Commons.Definitions

module Course =
    type Course =
        { CourseId: CourseId
          Name: string
          MaxStudents: int }
    
    with
        static member MkCourse name maxStudents =
            { CourseId = CourseId.New
              Name = name
              MaxStudents = maxStudents }
    
        member this.Rename newName =
            result {
                do! (newName <> this.Name) |> Result.ofBool "course name is the same"
                return { this with Name = newName }
            }
        
            