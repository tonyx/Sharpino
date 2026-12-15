
namespace Sharpino.Template.Models
open Sharpino.Template.Commons
open FsToolkit.ErrorHandling
open System

    type User = 
        { UserId: UserId
          Name: string 
          Todos: List<TodoId>
          
          }
        static member New name = 
            { 
                UserId = UserId.New
                Name = name 
                Todos = []
            }
        member this.Rename name = 
            { this with Name = name } |> Ok

        member this.AssignTodo (todoId: TodoId) = 
            result
                {
                    do! 
                        this.Todos 
                        |> List.exists (fun t -> t.Value = todoId.Value)
                        |> not
                        |> Result.requireTrue "Todo already assigned"
                    return 
                        { 
                            this with Todos = todoId :: this.Todos 
                        }
                }
        member this.DetatchTodo (todoId: TodoId) = 
            result
                {
                    do! 
                        this.Todos 
                        |> List.exists (fun t -> t.Value = todoId.Value)
                        |> Result.requireTrue "Todo not assigned"
                    return 
                        { 
                            this with Todos = this.Todos |> List.filter (fun t -> t.Value <> todoId.Value) 
                        }
                }

