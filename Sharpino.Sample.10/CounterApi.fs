namespace Sharpino.Sample._10

open System.Threading.Tasks
open Sharpino
open Sharpino.Core
open Sharpino.EventBroker
open Sharpino.RabbitMq
open Sharpino.Sample._10.Models.Account
open Sharpino.Sample._10.Models.AccountCommands
open Sharpino.Sample._10.Models.AccountEvents
open Sharpino.Sample._10.Models.Counter
open Sharpino.Sample._10.Models.Counter
open Sharpino.Sample._10.Models.Counter
open Sharpino.CommandHandler
open Sharpino.Storage
open Sharpino.CommandHandler
open Sharpino.Sample._10.Models.Events
open Sharpino.Sample._10.Models.Commands

open Sharpino.CommandHandler
open Sharpino.Core
open Sharpino.Sample._10.Models
open Sharpino.Sample._10.Models.Counter
open Sharpino.Sample._10.Infrastructure
open Sharpino.Storage
open FSharpPlus.Operators
open FsToolkit.ErrorHandling
open System
    
module CounterApi =
    let emptyMessageSenders: StreamName -> MessageSender =
        fun _ ->
            fun _ ->
                ValueTask.CompletedTask                

type CounterApi
    (eventStore: IEventStore<byte[]>,
     messageSenders: MessageSenders,
     counterStateViewer: AggregateViewer<CounterAggregate>,
     accountStateViewer: AggregateViewer<AccountAggregate>)
    =
    member this.CreateCounter (counter: Counter) =
        result
            {
                let! result = runInit<CounterAggregate, CounterEvents, byte[]> eventStore messageSenders (CounterAggregate counter)
                return result
            }
    member this.GetCounter (id: Guid) =
        result
            {
                let! (_, CounterAggregate result) = counterStateViewer id
                return result
            }
    member this.IncrementCounter (id: Guid) =
        result
            {
                let! counter = this.GetCounter id
                let! result = 
                    runAggregateCommand<CounterAggregate, CounterEvents, byte[]> id eventStore messageSenders Increment
                return result
            }
    member this.CreateAccount (account: Account) =
        result
            {
                let! result = runInit<AccountAggregate, AccountEvents, byte[]> eventStore messageSenders (AccountAggregate account)
                return result
            }
    member this.GetAccount (id: Guid) =
        result
            {
                let! (_, AccountAggregate result) = accountStateViewer id
                return result
            }        
            
    member this.IncrementManyCounters (ids: List<Guid>) =
        result
            {
                return!
                    runNAggregateCommands<CounterAggregate, CounterEvents, byte[]> ids eventStore messageSenders ([0 .. ids.Length - 1] |>> (fun _ -> Increment))
            }

    member this.IncrementManyCountersAsync (ids: List<Guid>) =
        taskResult
            {
                return!
                    runNAggregateCommandsMdAsync<CounterAggregate, CounterEvents, byte[]> ids eventStore messageSenders "md" ([0 .. ids.Length - 1] |>> (fun _ -> Increment)) None
            }
    
    member this.IncrementCountersAndAccounts (counterIds: List<Guid>, accountIds: List<Guid>) =
        result
            {
                let! preExecutedAggregateCommands =
                    counterIds
                    |> List.traverseResultM (fun id ->
                        preExecuteAggregateCommandMd<CounterAggregate, CounterEvents, byte[]> id eventStore messageSenders "md" Increment
                    )
                let! preExecuteAggregateCommands2 =
                    accountIds
                    |> List.traverseResultM (fun id ->
                        preExecuteAggregateCommandMd<AccountAggregate, AccountEvents, byte[]> id eventStore messageSenders "md" (AddAmount 1)
                    )
                let totalPreExecutedAggregateCommands =
                    preExecutedAggregateCommands @ preExecuteAggregateCommands2
                    
                return!    
                    runPreExecutedAggregateCommands2<byte[]> totalPreExecutedAggregateCommands eventStore messageSenders
            }