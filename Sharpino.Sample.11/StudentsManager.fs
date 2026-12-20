namespace Sharpino.Sample._11

open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open Microsoft.Extensions.Logging
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.Definitions

open Sharpino.EventBroker
open Sharpino.Sample._11.Student2
open Sharpino.Sample._11.StudentEvents2
open Sharpino.Sample._11.StudentCommands2
open Sharpino.Sample._11.Infrastructure
open Sharpino.Storage
open Sharpino
open System

module StudentManager2 =
    type StudentManager2
        (
            eventStore: IEventStore<string>,
            studentViewer: AggregateViewer<Student2Aggregate>,
            messageSenders: MessageSenders,
            allStudentsAggregateStatesViewer: unit -> Result<(EventId * Student2Aggregate) list, string>
        )
        =
        member this.AddStudent (student: Student2) =
            result
                {
                    return!
                        runInit<Student2Aggregate, StudentEvents2, string>
                        eventStore
                        messageSenders
                        (Student2Aggregate student)
                }
        
        member this.AddMultipleStudents (students: Student2[]) =
            result
                {
                    return!
                        runMultipleInit<Student2Aggregate, StudentEvents2, string>
                        eventStore
                        messageSenders
                        (students |> Array.map Student2Aggregate)
                }
        
        member this.GetStudent (id: Guid)  =
            result
                {
                    let! _, Student2Aggregate student = studentViewer id
                    return student
                }
        
        member this.AddAnnotationToStudent (id: Guid, note: string) =
            result
                {
                    let addNoteToStudent = AddAnnotation note
                    return!
                        runAggregateCommand<Student2Aggregate, StudentEvents2, string>
                        id
                        eventStore
                        messageSenders
                        addNoteToStudent
                }
        
        member this.GetAllStudents () =
            result
                {
                    let! students = allStudentsAggregateStatesViewer()
                    return (students |>> (snd >> fun (Student2Aggregate s) -> s))
                }        