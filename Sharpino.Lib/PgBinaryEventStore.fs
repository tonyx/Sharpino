namespace Sharpino

open System
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Logging
open Npgsql.FSharp
open Sharpino.PgStorage

module PgBinaryStore =

    [<Obsolete("This method is deprecated and will be removed in a future version. Please config log on appsettings.json")>]
    let setLogger (newLogger: ILogger) = ()

    type PgBinaryStore(readConnection: string, writeConnection: string, readAsBinary: RowReader -> (string -> byte[])) =
        inherit PgEventStoreBase<byte[]>(
            readConnection,
            writeConnection,
            readAsBinary,
            sqlBinary,
            builder.Services.BuildServiceProvider().GetRequiredService<ILogger<PgBinaryStore>>()
        )

        new(readConnection: string, writeConnection: string) =
            PgBinaryStore(readConnection, writeConnection, readAsBinary)

        new(connection: string, readAsBinary: RowReader -> (string -> byte[])) =
            PgBinaryStore(connection, connection, readAsBinary)

        new(connection: string) =
            PgBinaryStore(connection, connection)
