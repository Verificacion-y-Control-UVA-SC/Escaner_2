-- Funciones de administración de técnicos, usadas exclusivamente por
-- EscanerVC.Admin.App (herramienta local aparte, ver admin/) a través de la
-- service_role key de Supabase.
--
-- La tabla `tecnicos` (ver schema.sql) tiene RLS activado y sin políticas: con la
-- service_role key (que tiene BYPASSRLS) ya se puede hacer SELECT/UPDATE/DELETE directo
-- sobre la tabla vía PostgREST sin necesitar función alguna. Lo único que sí requiere una
-- función de Postgres es el hasheo de contraseñas nuevas (crypt() vive en el servidor),
-- así que estas dos funciones cubren exactamente eso: alta de técnico y reseteo de
-- contraseña. Ambas quedan otorgadas solo a service_role — nunca a anon/authenticated.
--
-- Aplicar en el SQL Editor del dashboard de Supabase (rol postgres/dueño), igual que
-- schema.sql.

create or replace function admin_crear_tecnico(p_usuario text, p_password text, p_nombre text)
returns table(id bigint, usuario text, nombre_tecnico text, created_at timestamptz)
language plpgsql
security definer
set search_path = public, extensions
as $$
begin
    return query
    insert into tecnicos (usuario, password_hash, nombre_tecnico)
    values (p_usuario, crypt(p_password, gen_salt('bf')), p_nombre)
    returning tecnicos.id, tecnicos.usuario, tecnicos.nombre_tecnico, tecnicos.created_at;
end;
$$;

create or replace function admin_resetear_password(p_id bigint, p_password text)
returns boolean
language plpgsql
security definer
set search_path = public, extensions
as $$
begin
    update tecnicos set password_hash = crypt(p_password, gen_salt('bf')) where id = p_id;
    return found;
end;
$$;

revoke all on function admin_crear_tecnico(text, text, text) from public;
revoke all on function admin_resetear_password(bigint, text) from public;
grant execute on function admin_crear_tecnico(text, text, text) to service_role;
grant execute on function admin_resetear_password(bigint, text) to service_role;
