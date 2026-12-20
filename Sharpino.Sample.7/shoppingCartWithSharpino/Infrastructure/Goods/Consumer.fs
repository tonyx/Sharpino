namespace ShoppingCart

open System
open System.Collections.Concurrent
open System.Text
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.Logging
open RabbitMQ.Client
open RabbitMQ.Client.Events
open Sharpino.Commons
open Sharpino.Definitions
open Sharpino.EventBroker
open Sharpino.Core
open Sharpino.RabbitMq
open ShoppingCart.Good
open ShoppingCart.GoodEvents
open ShoppingCart.Infrastructure

module GoodConsumer =
    type GoodConsumer(sp: IServiceProvider, logger: ILogger<GoodConsumer>, rb: RabbitMqReceiver) =
        inherit BackgroundService ()
        let factory = ConnectionFactory (HostName = "localhost")
        let connection =
            factory.CreateConnectionAsync()
            |> Async.AwaitTask
            |> Async.RunSynchronously
        let channel =
            connection.CreateChannelAsync ()
            |> Async.AwaitTask
            |> Async.RunSynchronously
        let queueDeclare =
            let streamName = GoodAggregate.Version + GoodAggregate.StorageName
            channel.QueueDeclareAsync (streamName, false, false, false, null)
            |> Async.AwaitTask
            |> Async.RunSynchronously

        let mutable fallBackAggregateStateRetriever: Option<AggregateViewer<GoodAggregate>> =
            None 
        
        let statePerAggregate =
            ConcurrentDictionary<AggregateId, EventId * GoodAggregate>()
     
        let consumer = AsyncEventingBasicConsumer channel
        do
            consumer.add_ReceivedAsync
                (fun _ ea ->
                    rb.BuildReceiver<GoodAggregate, GoodEvents, string> statePerAggregate fallBackAggregateStateRetriever ea
                )
            consumer.add_ShutdownAsync
                (fun _ ea ->
                    task
                        {
                            logger.LogInformation($"Good Consumer shutdown: {consumer.ShutdownReason}")
                            channel.Dispose()
                        }
                )
        
        member this.SetFallbackAggregateStateRetriever (aggregateViewer: AggregateViewer<GoodAggregate>) =
            fallBackAggregateStateRetriever <- Some aggregateViewer    
        
        member this.GetAggregateState (id: AggregateId) =
            if (statePerAggregate.ContainsKey id) then
                statePerAggregate.[id]
                |> Result.Ok
            else
                Result.Error "No state"
         
        override this.ExecuteAsync (stoppingToken) =
            channel.BasicConsumeAsync(queueDeclare.QueueName, true, consumer)
            
        override this.Dispose () =
            channel.Dispose()
