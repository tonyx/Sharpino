namespace Sharpino.Sample._14

open Sharpino.Sample._14.Definitions
open Sharpino.Sample._14.Student
open Sharpino.Sample._14.StudentEvents
open Sharpino.Sample._14.Infrastructure

open System
open Sharpino.Core
open FsToolkit.ErrorHandling

module StudentCommands =
    type StudentCommands =
        | Enroll of CourseId
        | Unenroll of CourseId
        | Rename of string
        interface AggregateCommand<StudentAggregate, StudentEvents> with
            member this.Execute (StudentAggregate student) =
                match this with
                | Enroll courseId ->
                    student.EnrollCourse courseId
                    |> Result.map (fun s -> (StudentAggregate s, [ EnrolledCourse courseId ]))
                | Unenroll courseId ->
                    student.UnenrollCourse courseId
                    |> Result.map (fun s -> (StudentAggregate s, [ UnenrolledCourse courseId ]))
                | Rename name ->
                    student.Rename name
                    |> Result.map (fun s -> (StudentAggregate s, [ Renamed name ]))
            member this.Undoer =
                match this with
                | Enroll courseId -> 
                    (
                        fun (StudentAggregate student) (viewer: AggregateViewer<StudentAggregate>) -> 
                            result {
                                return 
                                    fun () ->
                                        result {
                                            let! _, StudentAggregate state = viewer student.StudentId.Id
                                            let result =
                                                state.UnenrollCourse courseId
                                                |> Result.map (fun s -> StudentAggregate s, [ UnenrolledCourse courseId ])
                                            return! result
                                        }
                            }    
                    )
                    |> Some
                    
                | Unenroll courseId -> 
                    (
                        fun (StudentAggregate student) (viewer: AggregateViewer<StudentAggregate>) -> 
                            result {
                                return 
                                    fun () ->
                                        result {
                                            let! _, StudentAggregate state = viewer student.StudentId.Id
                                            let result =
                                                state.EnrollCourse courseId
                                                |> Result.map (fun s -> StudentAggregate s, [ EnrolledCourse courseId ])
                                            return! result
                                        }
                            }    
                    )
                    |> Some
                | Rename _ ->
                    None
