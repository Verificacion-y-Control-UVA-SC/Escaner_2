-- Esquema de login para Escáner V&C sobre Supabase/Postgres.
-- Reemplaza la hoja de Google Sheets del original (usuario/password/nombre en columnas
-- A/B/C) por una tabla real con contraseñas hasheadas y una función de verificación que
-- es la ÚNICA vía de acceso expuesta a la app de escritorio: la tabla en sí queda con RLS
-- activado y sin políticas (deny-by-default), así que ni siquiera con la anon key se puede
-- leer directamente — solo se puede invocar verificar_credenciales(usuario, password), que
-- nunca devuelve el hash.
--
-- Aplicar con el rol postgres (dueño): crea la tabla y la función como su dueño, para que
-- la función (SECURITY DEFINER) pueda leer la tabla saltándose RLS sin que el rol público
-- tenga acceso directo.

create extension if not exists pgcrypto;

create table if not exists tecnicos (
    id bigint generated always as identity primary key,
    usuario text not null unique,
    password_hash text not null,
    nombre_tecnico text,
    created_at timestamptz not null default now()
);

alter table tecnicos enable row level security;
-- Sin "create policy": ningún rol sin bypassrls puede hacer SELECT/INSERT/UPDATE/DELETE
-- directo sobre esta tabla, ni siquiera el dueño de una sesión autenticada normal.

create or replace function verificar_credenciales(p_usuario text, p_password text)
returns table(valido boolean, usuario_existe boolean, nombre_tecnico text)
language plpgsql
security definer
set search_path = public, extensions
as $$
declare
    v_row tecnicos%rowtype;
begin
    select * into v_row from tecnicos t where lower(t.usuario) = lower(p_usuario) limit 1;

    if not found then
        return query select false, false, null::text;
        return;
    end if;

    return query select
        (v_row.password_hash = crypt(p_password, v_row.password_hash)),
        true,
        v_row.nombre_tecnico;
end;
$$;

revoke all on function verificar_credenciales(text, text) from public;
grant execute on function verificar_credenciales(text, text) to anon;
