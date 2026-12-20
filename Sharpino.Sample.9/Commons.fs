namespace ItemManager

open System
open Sharpino
open Sharpino.Cache
open Sharpino.Core
open Sharpino.RabbitMq
open Sharpino.Sample._9
open Sharpino.Sample._9.Balance
open Sharpino.Sample._9.BalanceConsumer
open Sharpino.Sample._9.Course
open Sharpino.Sample._9.CourseConsumer
open Sharpino.Sample._9.Item
open Sharpino.Sample._9.ItemConsumer
open Sharpino.Sample._9.ReservationConsumer
open Sharpino.Sample._9.Student
open Sharpino.Sample._9.StudentConsumer
open Sharpino.Sample._9.Teacher
open Sharpino.Sample._9.TeacherConsumer
open Sharpino.Sample._9.Infrastructure
open Sharpino.Storage
open DotNetEnv

open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open System.Threading
open System.Threading.Tasks

module Common =

    Env.Load() |> ignore
    let connection = Environment.GetEnvironmentVariable("CONNECTION_STRING")

    let pgEventStore:IEventStore<string> = PgStorage.PgEventStore connection
    let memEventStore = MemoryStorage.MemoryStorage()

    let setUp (eventStore: IEventStore<string>) =
        eventStore.Reset ItemAggregate.Version ItemAggregate.StorageName
        eventStore.ResetAggregateStream ItemAggregate.Version ItemAggregate.StorageName
        eventStore.Reset CourseAggregate.Version CourseAggregate.StorageName
        eventStore.ResetAggregateStream CourseAggregate.Version CourseAggregate.StorageName
        eventStore.Reset StudentAggregate.Version StudentAggregate.StorageName
        eventStore.ResetAggregateStream StudentAggregate.Version StudentAggregate.StorageName
        eventStore.Reset BalanceAggregate.Version BalanceAggregate.StorageName
        eventStore.ResetAggregateStream BalanceAggregate.Version BalanceAggregate.StorageName
        eventStore.Reset TeacherAggregate.Version TeacherAggregate.StorageName
        eventStore.ResetAggregateStream TeacherAggregate.Version TeacherAggregate.StorageName
        eventStore.Reset ReservationAggregate.Version ReservationAggregate.StorageName
        eventStore.ResetAggregateStream ReservationAggregate.Version ReservationAggregate.StorageName
        AggregateCache3.Instance.Clear()

    let inline getHistoryAggregateStorageFreshStateViewer<'A, 'E, 'F
        when 'A : (member Serialize: 'F)
        and 'A : (member Id: Guid)
        and 'A : (static member Deserialize: 'F -> Result<'A, string>) 
        and 'A : (static member StorageName: string) 
        and 'A : (static member Version: string) 
        and 'E :> Event<'A>
        and 'E: (static member Deserialize: 'F -> Result<'E, string>)
        >
        (eventStore: IEventStore<'F>) 
        =
            fun (id: Guid) -> StateView.getHistoryAggregateFreshState<'A, 'E, 'F> id eventStore

    #if RABBITMQ
    let hostBuilder =
        Host.CreateDefaultBuilder()
            .ConfigureServices(fun (services: IServiceCollection) ->
                services.AddSingleton<RabbitMqReceiver>() |> ignore 
                services.AddHostedService<ItemConsumer>() |> ignore
                services.AddHostedService<ReservationConsumer>() |> ignore
                
                services.AddHostedService<BalanceConsumer>() |> ignore
                services.AddHostedService<CourseConsumer>() |> ignore
                services.AddHostedService<StudentConsumer>() |> ignore
                services.AddHostedService<TeacherConsumer>() |> ignore
            )
    let host = hostBuilder.Build()
    let hostTask = host.StartAsync()
    let services = host.Services
    #endif
