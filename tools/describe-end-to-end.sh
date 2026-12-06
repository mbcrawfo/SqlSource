#!/usr/bin/env bash
# Writes every sidecar of the test projects' queries from nothing: it deletes them, then runs
# `sqlsource describe --force` on each project against databases in a container of its engine.  It is no check: a
# person runs it after a change to a query or a case, to a schema or to a seed of the folders below, and in the pull
# request that raises a describer revision, since every sidecar entry records it, and reads the diff of what it wrote
# before committing it.  It has a part for each engine, which starts its own container and removes it:
# - PostgreSQL: the .sql.json files of the realistic cases under tests/DatabaseTests/Postgres/Realistic/Cases and of
#   the end-to-end queries under tests/DatabaseTests/Postgres/EndToEnd/Queries, EndToEnd/NodaTime/Queries,
#   EndToEnd/NetTopologySuite/Queries and EndToEnd/Json/Queries, against the databases "realistic", "app" and
#   "billing", each made from the schema.sql and seed.sql of Realistic/, EndToEnd/app/ and EndToEnd/billing/, and
#   "gis", made from those of EndToEnd/gis/ in a second container, of the PostGIS image of the tests, which
#   tools/build-postgis-image.sh builds on the same postgres image under the name the harness's PostgisContainer looks
#   for.  That image is kept, and the tests then use it.
#   It then writes the sidecars of examples/PostgresExamples the same way, against a database "examples" made from its
#   schema.sql on the PostGIS container, since the schema creates the extension postgis, and runs after a change to a
#   query or to the schema of the examples too.
# - SQL Server: the .sql.json files of the realistic cases under tests/DatabaseTests/SqlServer/Realistic/Cases and of
#   the end-to-end queries under tests/DatabaseTests/SqlServer/EndToEnd/Queries, EndToEnd/NodaTime/Queries,
#   EndToEnd/NetTopologySuite/Queries and EndToEnd/Json/Queries, against the databases "realistic", "app" and
#   "billing", each made from the schema.sql and seed.sql of Realistic/, EndToEnd/app/ and EndToEnd/billing/, with
#   EndToEnd/app/new-types.sql after the seed of "app", and of EndToEnd/UserClr/Queries against "user_clr", made from
#   the net48 build of tests/DatabaseTests/SqlServer.ClrType and the schema.sql and seed.sql of EndToEnd/user_clr/.
#   It then writes the sidecars of examples/SqlServerExamples the same way, against a database "examples" made from its
#   schema.sql, and runs after a change to a query or to the schema of those examples too.
# - MySQL and MariaDB: the .sql.json files of the end-to-end queries under tests/DatabaseTests/MySql/EndToEnd/Queries
#   and tests/DatabaseTests/MariaDb/EndToEnd/Queries, each against the database "app" of its own engine's container,
#   made from the schema.sql and seed.sql of the project's EndToEnd/app/.  Both parts are one helper, describe_family,
#   given what differs between the two engines.
# Given engines, by the names of ENGINES, it runs the parts of those alone, in the list's order and once each; given
# none, every part.  A part deletes and writes only its own engine's sidecars, so a run for one engine leaves the
# others' alone.
# It runs the tool as a project, where the other recording scripts run a test: a test project does not build until its
# sidecars are current.  Each image is the default image of its engine's tests, which the sidecars are recorded on, so
# SQLSOURCE_TESTS_POSTGRES_IMAGE, SQLSOURCE_TESTS_SQLSERVER_IMAGE, SQLSOURCE_TESTS_MYSQL_IMAGE and
# SQLSOURCE_TESTS_MARIADB_IMAGE are ignored.  It needs Docker.
# Usage: describe-end-to-end.sh [engine ...]
set -euo pipefail

# The engines that have a part, describe_<engine>, by the names that record-fixtures.sh takes.
ENGINES=(postgres mssql mysql mariadb)

POSTGRES_PROJECT='tests/DatabaseTests/Postgres'
POSTGRES_END_TO_END="$POSTGRES_PROJECT/EndToEnd"
POSTGRES_REALISTIC="$POSTGRES_PROJECT/Realistic"
POSTGRES_DATABASES=(realistic app billing)
# The database of PostGIS, on its own container.
POSTGIS_DATABASE='gis'
POSTGRES_PASSWORD='postgres'
POSTGRES_EXAMPLES='examples/PostgresExamples'
# The database of each engine's examples.
EXAMPLES_DATABASE='examples'

SQLSERVER_PROJECT='tests/DatabaseTests/SqlServer'
SQLSERVER_END_TO_END="$SQLSERVER_PROJECT/EndToEnd"
SQLSERVER_REALISTIC="$SQLSERVER_PROJECT/Realistic"
SQLSERVER_DATABASES=(realistic app billing)
SQLSERVER_EXAMPLES='examples/SqlServerExamples'
# The database of a CLR type of a user's own assembly, and the project whose net48 build is that assembly, under the
# name of its manifest.
SQLSERVER_CLR_DATABASE='user_clr'
SQLSERVER_CLR_PROJECT='tests/DatabaseTests/SqlServer.ClrType'
SQLSERVER_CLR_ASSEMBLY='SqlSource.DatabaseTests.SqlServer.ClrType'
# The password of sa, which SQL Server refuses unless it has three kinds of character and eight of them.
SQLSERVER_PASSWORD='Describe-End-To-End-1'
# The image's sqlcmd: -C trusts the server's own certificate, -I sets QUOTED_IDENTIFIER on, as SqlClient does, and -b
# fails on the first error.  Keep -I, so that the files run as SqlServerContainer runs them, with QUOTED_IDENTIFIER on;
# a default image whose sqlcmd is at another path changes this path.
SQLCMD=(/opt/mssql-tools18/bin/sqlcmd -C -I -b -S localhost -U sa -P "$SQLSERVER_PASSWORD")

# The password of root on the containers of MySQL and MariaDB, and their one database.
FAMILY_PASSWORD='describe-end-to-end'
FAMILY_DATABASE='app'

usage() {
    local IFS='|'
    echo "Usage: describe-end-to-end.sh [${ENGINES[*]} ...]" >&2
    exit 2
}

# Every argument is checked before a container starts or a file is deleted.
for argument in "$@"; do
    known=false
    for engine in "${ENGINES[@]}"; do
        if [[ "$engine" == "$argument" ]]; then known=true; fi
    done
    if [[ "$known" == false ]]; then usage; fi
done

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"
# shellcheck source=tools/platform.sh
source tools/platform.sh
# The default image of each engine is read from the registry, pinned_images, and not repeated here.
# shellcheck source=tools/pinned-images.sh
source tools/pinned-images.sh

# The containers that are running, which are removed however the script ends.
postgres_container=''
postgis_container=''
sqlserver_container=''
family_container=''
remove_containers() {
    local container
    for container in "$postgres_container" "$postgis_container" "$sqlserver_container" "$family_container"; do
        if [[ -n $container ]]; then
            run_docker rm -f "$container" >/dev/null
        fi
    done
}
trap remove_containers EXIT

# Starts a container of a PostgreSQL image, sets the variable named by the second argument to it, so that the trap
# removes it, and waits until the server answers.
start_postgres() {
    local image="$1" variable="$2" container ready
    printf 'Starting %s ... ' "$image"
    container="$(run_docker run -d -e "POSTGRES_PASSWORD=$POSTGRES_PASSWORD" -p 127.0.0.1::5432 "$image")"
    printf -v "$variable" '%s' "$container"

    # The entrypoint's first server listens on its socket alone, so the check asks over TCP, as the tool will.
    ready=false
    for _ in $(seq 60); do
        if run_docker exec "$container" pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1; then
            ready=true
            break
        fi
        sleep 1
    done
    if [[ $ready != true ]]; then
        echo 'failed: the server was not ready in 60 seconds' >&2
        exit 1
    fi
    echo 'done'
}

# The port on the host of a PostgreSQL container.
postgres_port() {
    run_docker port "$1" 5432/tcp | head -n 1 | sed 's/.*://'
}

# Creates the database on the container and runs the schema.sql and seed.sql of the folder on it.
create_postgres_database() {
    local container="$1" database="$2" folder="$3" file
    printf 'Creating the database %s ... ' "$database"
    run_docker exec "$container" psql -v ON_ERROR_STOP=1 -q -U postgres -c "CREATE DATABASE $database" >/dev/null
    for file in schema.sql seed.sql; do
        run_docker exec -i "$container" psql -v ON_ERROR_STOP=1 -q -U postgres -d "$database" \
            <"$folder/$file" >/dev/null
    done
    echo 'done'
}

describe_postgres() {
    local image postgis_image port postgis_port database folder connection connections=()
    image="$(pinned_images postgres default)"

    start_postgres "$image" postgres_container
    port="$(postgres_port "$postgres_container")"

    # The schemas and seeds are the files that PostgresDatabases of the PostgreSQL project applies, in the same order.
    for database in "${POSTGRES_DATABASES[@]}"; do
        folder="$POSTGRES_END_TO_END/$database"
        if [[ $database == realistic ]]; then
            folder="$POSTGRES_REALISTIC"
        fi
        create_postgres_database "$postgres_container" "$database" "$folder"
        connection="Host=127.0.0.1;Port=$port;Username=postgres;Password=$POSTGRES_PASSWORD;Database=$database"
        connections+=(--connection "$database=$connection")
    done

    # The PostGIS image, under the name that PostgisContainer looks for, so that the tests use it.
    postgis_image="$(tools/build-postgis-image.sh --name "$image")"
    tools/build-postgis-image.sh "$image"

    start_postgres "$postgis_image" postgis_container
    postgis_port="$(postgres_port "$postgis_container")"
    create_postgres_database "$postgis_container" "$POSTGIS_DATABASE" "$POSTGRES_END_TO_END/$POSTGIS_DATABASE"
    connection="Host=127.0.0.1;Port=$postgis_port;Username=postgres;Password=$POSTGRES_PASSWORD"
    connections+=(--connection "$POSTGIS_DATABASE=$connection;Database=$POSTGIS_DATABASE")

    find "$POSTGRES_END_TO_END/Queries" "$POSTGRES_END_TO_END/NodaTime/Queries" \
        "$POSTGRES_END_TO_END/NetTopologySuite/Queries" "$POSTGRES_END_TO_END/Json/Queries" \
        "$POSTGRES_REALISTIC/Cases" -name '*.sql.json' -type f -delete

    dotnet run --project src/SqlSource.Tool -- \
        describe --force "$POSTGRES_PROJECT/Postgres.csproj" "${connections[@]}"

    run_docker rm -f "$postgres_container" >/dev/null
    postgres_container=''

    # The examples: their schema on a database of their own, on the PostGIS container, since the schema creates the
    # extension postgis, and their project described with that connection, under the logical database that its queries
    # belong to, named after their dialect.
    printf 'Creating the database %s ... ' "$EXAMPLES_DATABASE"
    run_docker exec "$postgis_container" psql -v ON_ERROR_STOP=1 -q -U postgres \
        -c "CREATE DATABASE $EXAMPLES_DATABASE" >/dev/null
    run_docker exec -i "$postgis_container" psql -v ON_ERROR_STOP=1 -q -U postgres -d "$EXAMPLES_DATABASE" \
        <"$POSTGRES_EXAMPLES/schema.sql" >/dev/null
    echo 'done'

    find "$POSTGRES_EXAMPLES" -name '*.sql.json' -type f -delete

    connection="Host=127.0.0.1;Port=$postgis_port;Username=postgres;Password=$POSTGRES_PASSWORD"
    dotnet run --project src/SqlSource.Tool -- \
        describe --force "$POSTGRES_EXAMPLES/PostgresExamples.csproj" \
        --connection "postgres=$connection;Database=$EXAMPLES_DATABASE"

    run_docker rm -f "$postgis_container" >/dev/null
    postgis_container=''
}

describe_mssql() {
    local image port deadline database folder file files connection connections=() bits
    image="$(pinned_images sqlserver default)"

    # The image is built for x64 alone, which an arm64 host runs under emulation.  Keep --platform linux/amd64.
    printf 'Starting %s ... ' "$image"
    sqlserver_container="$(run_docker run -d --platform linux/amd64 -e ACCEPT_EULA=Y \
        -e "MSSQL_SA_PASSWORD=$SQLSERVER_PASSWORD" -p 127.0.0.1::1433 "$image")"
    port="$(run_docker port "$sqlserver_container" 1433/tcp | head -n 1 | sed 's/.*://')"

    # A try can wait for its login as long as -l allows, so the limit is a time, not a count of tries.
    deadline=$((SECONDS + 120))
    until run_docker exec "$sqlserver_container" "${SQLCMD[@]}" -l 5 -Q 'SELECT 1' >/dev/null 2>&1; do
        if ((SECONDS >= deadline)); then
            echo 'failed: the server was not ready in 120 seconds' >&2
            exit 1
        fi
        sleep 1
    done
    echo 'done'

    # The schemas and seeds are the files that SqlServerDatabases of the SQL Server project applies, in the same order:
    # those of "realistic", then those of "app", with new-types.sql after them, since the default image is SQL Server
    # 2025, then those of "billing".  sqlcmd splits each at its lines of GO, and -f 65001 names the files' code page,
    # UTF-8, rather than leaving it to sqlcmd's default.  Keep -f 65001 on the run of each file, so that each is read as
    # UTF-8, as SqlServerContainer reads it.
    for database in "${SQLSERVER_DATABASES[@]}"; do
        printf 'Creating the database %s ... ' "$database"
        run_docker exec "$sqlserver_container" "${SQLCMD[@]}" -Q "CREATE DATABASE [$database]" >/dev/null
        folder="$SQLSERVER_END_TO_END/$database"
        if [[ $database == realistic ]]; then
            folder="$SQLSERVER_REALISTIC"
        fi
        files=(schema.sql seed.sql)
        if [[ $database == app ]]; then
            files+=(new-types.sql)
        fi
        for file in "${files[@]}"; do
            run_docker exec -i "$sqlserver_container" "${SQLCMD[@]}" -d "$database" -f 65001 -i /dev/stdin \
                <"$folder/$file" >/dev/null
        done
        echo 'done'
        connection="Server=127.0.0.1,$port;User ID=sa;Password=$SQLSERVER_PASSWORD;TrustServerCertificate=True"
        connections+=(--connection "$database=$connection;Database=$database")
    done

    # The database of a CLR type of a user's own assembly, by the steps of UserClrDatabase of the SQL Server project:
    # CLR enabled on the server, the net48 build trusted by its hash, since clr strict security is on, and created in
    # the database from its bytes, then the schema and seed of its folder.
    printf 'Creating the database %s ... ' "$SQLSERVER_CLR_DATABASE"
    dotnet build "$SQLSERVER_CLR_PROJECT" -f net48 -c Release >/dev/null
    bits="0x$(od -An -v -tx1 "$SQLSERVER_CLR_PROJECT/bin/Release/net48/$SQLSERVER_CLR_ASSEMBLY.dll" | tr -d ' \n')"
    run_docker exec -i "$sqlserver_container" "${SQLCMD[@]}" -i /dev/stdin >/dev/null <<SQL
EXEC sys.sp_configure N'show advanced options', 1;
RECONFIGURE;
EXEC sys.sp_configure N'clr enabled', 1;
RECONFIGURE;
GO
DECLARE @bits varbinary(max) = $bits;
DECLARE @hash varbinary(64) = HASHBYTES('SHA2_512', @bits);
IF NOT EXISTS (SELECT 1 FROM sys.trusted_assemblies WHERE hash = @hash)
    EXEC sys.sp_add_trusted_assembly @hash, N'$SQLSERVER_CLR_ASSEMBLY';
GO
CREATE DATABASE [$SQLSERVER_CLR_DATABASE];
GO
SQL
    run_docker exec -i "$sqlserver_container" "${SQLCMD[@]}" -d "$SQLSERVER_CLR_DATABASE" -i /dev/stdin >/dev/null <<SQL
CREATE ASSEMBLY [$SQLSERVER_CLR_ASSEMBLY] FROM $bits WITH PERMISSION_SET = SAFE;
SQL
    for file in schema.sql seed.sql; do
        run_docker exec -i "$sqlserver_container" "${SQLCMD[@]}" -d "$SQLSERVER_CLR_DATABASE" -f 65001 -i /dev/stdin \
            <"$SQLSERVER_END_TO_END/$SQLSERVER_CLR_DATABASE/$file" >/dev/null
    done
    echo 'done'
    connections+=(--connection "$SQLSERVER_CLR_DATABASE=$connection;Database=$SQLSERVER_CLR_DATABASE")

    find "$SQLSERVER_END_TO_END/Queries" "$SQLSERVER_END_TO_END/NodaTime/Queries" \
        "$SQLSERVER_END_TO_END/NetTopologySuite/Queries" "$SQLSERVER_END_TO_END/Json/Queries" \
        "$SQLSERVER_END_TO_END/UserClr/Queries" "$SQLSERVER_REALISTIC/Cases" -name '*.sql.json' -type f -delete

    dotnet run --project src/SqlSource.Tool -- \
        describe --force "$SQLSERVER_PROJECT/SqlServer.csproj" "${connections[@]}"

    # The examples: their schema on a database of their own, and their project described with that connection, under
    # the logical database that its queries belong to, named after their dialect.
    printf 'Creating the database %s ... ' "$EXAMPLES_DATABASE"
    run_docker exec "$sqlserver_container" "${SQLCMD[@]}" -Q "CREATE DATABASE [$EXAMPLES_DATABASE]" >/dev/null
    run_docker exec -i "$sqlserver_container" "${SQLCMD[@]}" -d "$EXAMPLES_DATABASE" -f 65001 -i /dev/stdin \
        <"$SQLSERVER_EXAMPLES/schema.sql" >/dev/null
    echo 'done'

    find "$SQLSERVER_EXAMPLES" -name '*.sql.json' -type f -delete

    connection="Server=127.0.0.1,$port;User ID=sa;Password=$SQLSERVER_PASSWORD;TrustServerCertificate=True"
    dotnet run --project src/SqlSource.Tool -- \
        describe --force "$SQLSERVER_EXAMPLES/SqlServerExamples.csproj" \
        --connection "mssql=$connection;Database=$EXAMPLES_DATABASE"

    run_docker rm -f "$sqlserver_container" >/dev/null
    sqlserver_container=''
}

# Writes the sidecars of the end-to-end queries of a project of MySQL or MariaDB against its database "app", on a
# container of the engine's default image.  Its arguments are what differs between the two engines: the engine's word
# in the registry, the project's folder, the variable of the image that sets root's password, the client and admin
# programs of the image, and the server's options, which are those that the harness's container gives the server
# (tests/DatabaseTests/TestHarness/MySqlContainer.cs and MariaDbContainer.cs), so that both describe on one setting.
describe_family() {
    local engine="$1" project="$2" password_variable="$3" client="$4" admin="$5"
    shift 5
    local options=("$@") image port deadline connection
    image="$(pinned_images "$engine" default)"

    printf 'Starting %s ... ' "$image"
    family_container="$(run_docker run -d -e "$password_variable=$FAMILY_PASSWORD" -p 127.0.0.1::3306 "$image" \
        "${options[@]}")"

    # The entrypoint's first server listens on its socket alone, so the check asks over TCP, as the tool will.  The
    # admin program's ping answers with success whether or not the password is right, once a server listens.
    deadline=$((SECONDS + 120))
    until run_docker exec -e "MYSQL_PWD=$FAMILY_PASSWORD" "$family_container" "$admin" ping -h 127.0.0.1 -u root \
        >/dev/null 2>&1; do
        if ((SECONDS >= deadline)); then
            echo 'failed: the server was not ready in 120 seconds' >&2
            exit 1
        fi
        sleep 1
    done
    echo 'done'
    port="$(run_docker port "$family_container" 3306/tcp | head -n 1 | sed 's/.*://')"

    # The schema and the seed are the files that the project's fixture applies, in the same order, through the client,
    # which stops at the first error.  The client is told the files' character set, utf8mb4, as the driver sends them,
    # and reads the password from MYSQL_PWD, which both images' clients read, so that it warns of none on the command
    # line.
    printf 'Creating the database %s ... ' "$FAMILY_DATABASE"
    run_docker exec -e "MYSQL_PWD=$FAMILY_PASSWORD" "$family_container" "$client" -h 127.0.0.1 -u root \
        -e "CREATE DATABASE $FAMILY_DATABASE"
    cat "$project/EndToEnd/$FAMILY_DATABASE/schema.sql" "$project/EndToEnd/$FAMILY_DATABASE/seed.sql" |
        run_docker exec -i -e "MYSQL_PWD=$FAMILY_PASSWORD" "$family_container" "$client" -h 127.0.0.1 -u root \
            --default-character-set=utf8mb4 "$FAMILY_DATABASE"
    echo 'done'

    find "$project/EndToEnd/Queries" -name '*.sql.json' -type f -delete

    connection="Server=127.0.0.1;Port=$port;User ID=root;Password=$FAMILY_PASSWORD;Database=$FAMILY_DATABASE"
    dotnet run --project src/SqlSource.Tool -- \
        describe --force "$project/$(basename "$project").csproj" --connection "$FAMILY_DATABASE=$connection"

    run_docker rm -f "$family_container" >/dev/null
    family_container=''
}

describe_mysql() {
    describe_family mysql tests/DatabaseTests/MySql MYSQL_ROOT_PASSWORD mysql mysqladmin \
        --log-bin-trust-function-creators=1
}

# MariaDB's images keep the server's settings in /etc/mysql/mariadb.cnf, which the harness names, since its module
# writes over /etc/mysql/my.cnf.
describe_mariadb() {
    describe_family mariadb tests/DatabaseTests/MariaDb MARIADB_ROOT_PASSWORD mariadb mariadb-admin \
        --defaults-file=/etc/mysql/mariadb.cnf
}

# The parts of the engines named, or of every engine, in the order of ENGINES and once each.
for engine in "${ENGINES[@]}"; do
    named=false
    for argument in "$@"; do
        if [[ "$argument" == "$engine" ]]; then named=true; fi
    done
    if [[ $# -eq 0 || "$named" == true ]]; then
        "describe_$engine"
    fi
done
