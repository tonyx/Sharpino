namespace Sharpino.Sample._11

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open FsToolkit.ErrorHandling
open System.Text.Json
open Sharpino.Sample._11.Definitions

module  Course =

    let maximumNumberOfTeachers = 3
    type Course =
        {
            CourseId: CourseId
            Name: string
            Students: List<StudentId>
            MaxNumberOfStudents: int
        }
        
        with
            static member MkCourse (name: string, maxNumberOfStudents: int) =
                { CourseId = CourseId.New; Name = name; Students = List.empty; MaxNumberOfStudents = maxNumberOfStudents }
                    
            member this.Enroll (studentId: StudentId) =
                result
                    {
                        do! 
                            (this.Students.Length < this.MaxNumberOfStudents)
                            |> Result.ofBool "course is full"
                        
                        return    
                            {     
                                this
                                    with
                                        Students = this.Students @ [studentId]
                            }
                    }
                
            member this.Unenroll (studentId: StudentId) =
                result
                    {
                        do! 
                            this.Students
                            |> List.exists (fun x -> x = studentId)
                            |> Result.ofBool "there is no such student"
                        return
                            {
                                this
                                    with
                                        Students =
                                            this.Students |> List.filter (fun x -> x <> studentId)
                            }
                    }
            
   