namespace Sharpino.Template

open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open Sharpino
open Sharpino.Cache
open FSharpPlus.Operators
open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.Storage

open Sharpino.Template.Models
open Sharpino.Template.Models.Details
open Sharpino.Template.Models.DetailsRefactor
open Sharpino.Template.Commons
open Sharpino.Template.Infrastructure
open Sharpino.MemoryStorage

open FsToolkit.ErrorHandling
open System

module TodosManager =

    type AggregateViewerAsync2<'A> = Option<CancellationToken> -> Guid -> Task<Result<int * 'A,string>>

    type TodoManager 
        (messageSenders: MessageSenders, 
        eventStore: IEventStore<string>, 
        todosViewer: AggregateViewer<TodoAggregate>, 
        usersViewer: AggregateViewer<UserAggregate>,
        todosViewerAsync: AggregateViewerAsync2<TodoAggregate>,
        usersViewerAsync: AggregateViewerAsync2<UserAggregate>
        ) =

        new() =
            let memoryStorage = new MemoryStorage()
            let todosViewer: AggregateViewer<TodoAggregate> = fun id -> getAggregateStorageFreshStateViewer<TodoAggregate, TodoEvents, string> memoryStorage id
            let usersViewer: AggregateViewer<UserAggregate> = fun id -> getAggregateStorageFreshStateViewer<UserAggregate, UserEvents, string> memoryStorage id
            let todosViewerAsync = getAggregateStorageFreshStateViewerAsync<TodoAggregate, TodoEvents, string> memoryStorage 
            let usersViewerAsync = getAggregateStorageFreshStateViewerAsync<UserAggregate, UserEvents, string> memoryStorage 
            TodoManager(NoSender, memoryStorage, todosViewer, usersViewer, todosViewerAsync, usersViewerAsync)
        
        member this.AddTodo (todo: Todo) =
            result
                {
                    return!
                        TodoAggregate todo
                        |> runInit<TodoAggregate, TodoEvents, string> eventStore  messageSenders 
                }

        member this.AddTodoAsync (todo: Todo) (ct: Option<CancellationToken>) =
            taskResult
                {
                    return!
                        runInitAsync<TodoAggregate, TodoEvents, string> eventStore messageSenders (TodoAggregate todo) ct
                }

        member this.AddUser (user: User) =
            result
                {
                    return!
                        UserAggregate user
                        |> runInit<UserAggregate, UserEvents, string> eventStore messageSenders
                }

        member this.AddUserAsync (user: User) (ct: Option<CancellationToken>) =
            taskResult
                {
                    return!
                        runInitAsync<UserAggregate, UserEvents, string> eventStore messageSenders (UserAggregate user) ct
                }

        member this.AssignTodo (userId: UserId) (todoId: TodoId) =
            result
                {
                    return!
                        UserCommands.AssignTodo todoId
                        |> runAggregateCommand<UserAggregate, UserEvents, string> userId.Value eventStore messageSenders
                }

        member this.AssignTodoAsync (userId: UserId) (todoId: TodoId) (ct: Option<CancellationToken>) =
            taskResult {
                let command = UserCommands.AssignTodo todoId
                return! 
                    runAggregateCommandMdAsync<UserAggregate, UserEvents, string> userId.Value eventStore messageSenders "" command ct
            }

        member this.DetachTodo (userId: UserId) (todoId: TodoId) =
            result
                {
                    return!
                        UserCommands.DetachTodo todoId
                        |> runAggregateCommand<UserAggregate, UserEvents, string> userId.Value eventStore messageSenders
                }

        member this.DetachTodoAsync (userId: UserId) (todoId: TodoId) (ct: Option<CancellationToken>) =
            taskResult
                {
                    let command = UserCommands.DetachTodo todoId
                    return!
                        runAggregateCommandMdAsync<UserAggregate, UserEvents, string> userId.Value eventStore messageSenders "" command ct
                }

        member this.GetAllTodos () =
            result
                {
                    let! todos = StateView.getAggregateStatesInATimeInterval<TodoAggregate, TodoEvents, string> eventStore DateTime.MinValue DateTime.MaxValue
                    return (todos |> List.map (fun (_, TodoAggregate t) -> t))
                }

        member this.GetAllTodosAsync (ct: Option<CancellationToken>) =
            taskResult
                {
                    let! todos = StateView.getAggregateStatesInATimeIntervalAsync<TodoAggregate, TodoEvents, string> eventStore DateTime.MinValue DateTime.MaxValue ct
                    return (todos |> List.map (fun (_, TodoAggregate t) -> t))
                }

        member this.GetTodosOfUser (userId: UserId) =
            result
                {
                    let! _, UserAggregate user = usersViewer userId.Value
                    let! todos = 
                        user.Todos 
                        |> List.map (fun todoId -> todoId.Value |> todosViewer) 
                        |> Result.sequence

                    return todos |> List.ofArray |> List.map (fun (_, TodoAggregate t) -> t)
                }

        member this.GetTodosOfUserAsync (userId: UserId) (ct: Option<CancellationToken>) =
            taskResult {
                let! _, UserAggregate user = usersViewerAsync ct userId.Value
                let! todos = 
                    user.Todos 
                    |> List.map (fun todoId -> todoId.Value |> todosViewer) 
                    |> Result.sequence

                return todos |> List.ofArray |> List.map (fun (_, TodoAggregate t) -> t)
            }

        member this.GetUserDetails (userId: UserId) =
            let detailsBuilder =
                fun () ->
                    let refresher =
                        fun () ->
                            result
                                {
                                    let! _, UserAggregate user = usersViewer userId.Value
                                    let! todos = 
                                        this.GetTodosOfUser userId
                                    return (user, todos)
                                }
                    result {
                        let! user, todos = refresher ()
                        return
                            {
                                User = user
                                Todos = todos
                                Refresher = refresher
                            } 
                            :> RefreshableAsync<UserDetails>
                            ,
                            userId.Value:: (todos |> List.map (fun t -> t.TodoId.Value))
                    }
            let key = DetailsCacheKey.OfType typeof<UserDetails> userId.Value 
            StateView.getRefreshableDetails<UserDetails> detailsBuilder key


        member this.GetRefreshableUserDetailsAsync (userId: UserId) (ct: Option<CancellationToken>) =
            let detailsBuilder =
                fun (ct: Option<CancellationToken>) ->
                    let refresher =
                        fun (ct: Option<CancellationToken>) ->
                            taskResult
                                {
                                    let! _, UserAggregate user = usersViewerAsync ct userId.Value
                                    let! todos = 
                                        this.GetTodosOfUserAsync userId ct
                                    return 
                                        {
                                            User = user

                                            Todos = todos
                                        } 
                                }
                    taskResult {
                        let! userDetails = refresher ct
                        return
                            {
                                UserDetails = userDetails
                                RefresherAsync = refresher
                            } 
                            :> RefreshableAsync<RefreshableUserDetailsAsync>
                            ,
                            userId.Value:: (userDetails.Todos |> List.map (fun t -> t.TodoId.Value))
                    }
            let key = DetailsCacheKey.OfType typeof<RefreshableUserDetailsAsync> userId.Value 
            StateView.getRefreshableDetailsTaskResultAsync<RefreshableUserDetailsAsync> (fun ct -> detailsBuilder ct) key ct

        member this.RenameTodo (id: TodoId) (newName: string) =
            result
                {
                    return!
                        TodoCommands.Rename newName
                        |> runAggregateCommand<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders
                }

        member this.RenameTodoAsync (id: TodoId) (newName: string) (ct: Option<CancellationToken>)=
            taskResult
                {
                    let command = TodoCommands.Rename newName
                    return!
                        runAggregateCommandMdAsync<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders "" command ct
                }


        member this.RenameUser (id: UserId) (newName: string) =
            result
                {
                    return!
                        UserCommands.Rename newName
                        |> runAggregateCommand<UserAggregate, UserEvents, string> id.Value eventStore messageSenders
                }

        member this.RenameUserAsync (id: UserId) (newName: string) (ct: Option<CancellationToken>)= 
            taskResult {
                let command = UserCommands.Rename newName
                return! 
                    runAggregateCommandMdAsync<UserAggregate, UserEvents, string> id.Value eventStore messageSenders "" command ct
            }

        member this.Start (id: TodoId) =
            result
                {
                    return!  
                        Activate DateTime.Now
                        |> runAggregateCommand<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders
                }

        member this.StartAsync (id: TodoId) (ct: Option<CancellationToken>)= 
            taskResult {
                let command = Activate DateTime.Now
                return! 
                    runAggregateCommandMdAsync<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders "" command ct
            }


        member this.Complete (id: TodoId) =
            result
                {
                    return! 
                        Complete DateTime.Now
                        |> runAggregateCommand<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders 
                }

        member this.CompleteAsync (id: TodoId) (ct: Option<CancellationToken>)= 
            taskResult {
                let command = Complete DateTime.Now
                return! 
                    runAggregateCommandMdAsync<TodoAggregate, TodoEvents, string> id.Value eventStore messageSenders "" command ct
            }

        member this.GetTodo (id: TodoId) =
            result
                {
                    let! _, TodoAggregate result = todosViewer id.Value
                    return result
                }

        member this.GetTodoAsync (id: TodoId) (ct: Option<CancellationToken>)= 
            taskResult {
                let! _, TodoAggregate result = todosViewer id.Value
                return result
            }

        member this.DeleteTodo (id: TodoId) =
            result
                {
                    return!
                        runDelete<TodoAggregate, TodoEvents, string> eventStore messageSenders id.Value (fun _ -> true)
                }
                
        member this.DeleteTodoAsync (id: TodoId) (ct: Option<CancellationToken>)= 
            taskResult {
                return! 
                    runDelete<TodoAggregate, TodoEvents, string> eventStore messageSenders id.Value (fun _ -> true)
            }

        member this.GetTodosAsync (?ct: CancellationToken) =
            taskResult
                {
                    let ct = defaultArg ct CancellationToken.None
                    let! todos = StateView.getAggregateStatesInATimeIntervalAsync<TodoAggregate, TodoEvents, string> eventStore DateTime.MinValue DateTime.MaxValue  (ct |> Some)
                    return 
                        todos 
                        |> List.map (fun (_, TodoAggregate t) -> t)
                }

