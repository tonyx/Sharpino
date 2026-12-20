namespace Sharpino.Sample._15

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open FsToolkit.ErrorHandling
open System.Text.Json
open Sharpino.Sample._15.Commons.Definitions

module Student =
    type Student = 
        { StudentId: StudentId
          Name: string
          MaxCourses: int }
    
    with
        static member MkStudent name maxCourses =
            { StudentId = StudentId.New
              Name = name
              MaxCourses = maxCourses }
    
        member this.Rename newName =
            { this with Name = newName } |> Ok
        
            
