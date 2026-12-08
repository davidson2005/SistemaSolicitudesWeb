#!/usr/bin/env python3
"""
Prueba de humo de la API por HTTP: recorre el ciclo completo de una orden con un usuario de cada uno de los 8 roles.

Uso (solo contra una base de PRUEBA: crea usuarios, catálogos, material y herramienta nuevos que no se pueden borrar):

    set HUMO_URL=http://localhost:5199/api/
    set HUMO_ADMIN_CORREO=admin@sistemas.edu.mx
    set HUMO_ADMIN_CONTRASENA=Admin123*
    python Scripts\\PruebaDeHumo.py --base-de-prueba

Solo corre contra localhost, a menos que se defina HUMO_PERMITIR_OTRO_HOST=SI (y entonces exige https). Las contraseñas de los usuarios que
crea son al azar y al final los desactiva (los usuarios, catálogos, material y herramienta de la prueba quedan en la base).

No necesita librerías externas (solo Python 3). Termina con código 0 si todo salió como se esperaba y con 1 si algo falló.
"""
import json
import os
import secrets
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

URL = os.environ.get("HUMO_URL", "http://localhost:5199/api/").rstrip("/") + "/"
ADMIN_CORREO = os.environ.get("HUMO_ADMIN_CORREO", "")
ADMIN_CONTRASENA = os.environ.get("HUMO_ADMIN_CONTRASENA", "")

# Ids de los roles sembrados por la migración (RolConfiguracion)
ROL = {"SUPER_ADMIN": 1, "TECNICO": 2, "JEFE_EJECUTOR": 3, "SOLICITANTE": 4, "JEFE_AREA_SOLICITANTE": 5,
       "JEFE_OFICINA": 6, "SUBDIR_ADMIN": 7, "FINANZAS": 8}

JPG = bytes([0xFF, 0xD8, 0xFF, 0xE0]) + bytes(100) + bytes([0xFF, 0xD9])
PDF = b"%PDF-1.4\n1 0 obj<<>>endobj\n%%EOF\n"

# Contraseñas al azar de esta corrida (cumplen la política: 8 o más caracteres)
TEMPORAL = "T" + secrets.token_urlsafe(12)
DEFINITIVA = "D" + secrets.token_urlsafe(12)

pasaron = 0
fallos = []


def verifica(nombre, real, esperado):
    global pasaron
    if real == esperado:
        pasaron += 1
    else:
        fallos.append(f"{nombre}: se esperaba {esperado!r} y llegó {real!r}")


def exito(nombre, respuesta):
    """Un 200 o 204; si no, anota la falla con el mensaje que devolvió la API."""
    estado, cuerpo = respuesta
    if estado in (200, 204):
        global pasaron
        pasaron += 1
    else:
        fallos.append(f"{nombre}: la API respondió {estado}: {cuerpo if not isinstance(cuerpo, bytes) else cuerpo[:120]}")
    return respuesta


def llamar(metodo, ruta, cuerpo=None, token=None, multipart=None):
    cabeceras = {}
    datos = None
    if multipart is not None:
        limite = uuid.uuid4().hex
        partes = []
        for nombre, valor in multipart.get("campos", {}).items():
            partes.append(f'--{limite}\r\nContent-Disposition: form-data; name="{nombre}"\r\n\r\n{valor}\r\n'.encode())
        for nombre, (archivo, tipo, contenido) in multipart.get("archivos", {}).items():
            partes.append((f'--{limite}\r\nContent-Disposition: form-data; name="{nombre}"; filename="{archivo}"\r\n'
                           f"Content-Type: {tipo}\r\n\r\n").encode() + contenido + b"\r\n")
        datos = b"".join(partes) + f"--{limite}--\r\n".encode()
        cabeceras["Content-Type"] = f"multipart/form-data; boundary={limite}"
    elif cuerpo is not None:
        datos = json.dumps(cuerpo).encode()
        cabeceras["Content-Type"] = "application/json"
    if token:
        cabeceras["Authorization"] = "Bearer " + token
    peticion = urllib.request.Request(URL + ruta, data=datos, method=metodo, headers=cabeceras)
    try:
        with urllib.request.urlopen(peticion) as r:
            crudo = r.read()
            tipo = r.headers.get("Content-Type", "")
            return r.status, (json.loads(crudo) if crudo and "json" in tipo else crudo)
    except urllib.error.HTTPError as e:
        crudo = e.read()
        try:
            return e.code, json.loads(crudo) if crudo else None
        except ValueError:
            return e.code, crudo


def iniciar_sesion(correo, contrasena):
    estado, r = llamar("POST", "Authenthi/Login", {"correo": correo, "contrasena": contrasena})
    return estado, (r.get("token") if isinstance(r, dict) else None), r


def paso(titulo):
    print(f"\n== {titulo}")


def main():
    if "--base-de-prueba" not in sys.argv:
        print("Este script crea datos que no se pueden borrar. Ejecútalo con --base-de-prueba solo contra una base de PRUEBA.")
        return 2
    destino = urllib.parse.urlparse(URL)
    es_local = destino.hostname in ("localhost", "127.0.0.1", "::1")
    if not es_local and os.environ.get("HUMO_PERMITIR_OTRO_HOST") != "SI":
        print(f"{destino.hostname} no es localhost. Este script crea cuentas con roles reales: no lo corras contra un servidor real. "
              "Si de verdad es una base de prueba, define HUMO_PERMITIR_OTRO_HOST=SI.")
        return 2
    if not es_local and destino.scheme != "https":
        print("Fuera de localhost la contraseña del administrador y los tokens viajarían sin cifrar: usa https.")
        return 2
    if not ADMIN_CORREO or not ADMIN_CONTRASENA:
        print("Define HUMO_ADMIN_CORREO y HUMO_ADMIN_CONTRASENA (un SUPER_ADMIN que ya exista).")
        return 2

    sufijo = time.strftime("%H%M%S")

    paso("Administrador")
    estado, admin, _ = iniciar_sesion(ADMIN_CORREO, ADMIN_CONTRASENA)
    verifica("login del administrador", estado, 200)
    if not admin:
        print("No se pudo iniciar sesión como administrador; se detiene.")
        return 1

    paso("Catálogos (RF-004)")
    estado, edificio = llamar("POST", "CatalogosAdmin/edificios", {"nombre": f"Edificio humo {sufijo}", "ubicacion": "Norte"}, admin)
    verifica("crear edificio", estado, 200)
    estado, tipo = llamar("POST", "CatalogosAdmin/tipos-servicio", {"nombre": f"Eléctrico humo {sufijo}"}, admin)
    verifica("crear tipo de servicio", estado, 200)
    estado, estados = llamar("GET", "CatalogosAdmin/estados", token=admin)
    verifica("listar estados", estado, 200)
    activa = next((e for e in estados if e["nombre"] == "Activa"), None)
    verifica("existe el estado Activa", activa is not None, True)
    estado, condiciones = llamar("GET", "CatalogosAdmin/condiciones", token=admin)
    verifica("listar condiciones", estado and bool(condiciones), True)
    estado, _ = llamar("DELETE", f"CatalogosAdmin/estados/{activa['id']}", token=admin)
    verifica("el estado Activa no se elimina", estado, 409)

    paso("Usuarios, contraseña temporal y áreas")
    estado, area = llamar("POST", "Areas", {"nombre": f"Área humo {sufijo}", "edificioId": edificio["id"]}, admin)
    verifica("crear área", estado, 200)
    usuarios = {}
    for clave, rol in [("solicitante", "SOLICITANTE"), ("jefe_area", "JEFE_AREA_SOLICITANTE"), ("jefe_ejecutor", "JEFE_EJECUTOR"),
                       ("tecnico", "TECNICO"), ("jefe_oficina", "JEFE_OFICINA"), ("subdir", "SUBDIR_ADMIN"), ("finanzas", "FINANZAS")]:
        correo = f"humo.{clave}.{sufijo}@prueba.mx"
        estado, u = llamar("POST", "Usuarios", {"nombre": clave.replace("_", " ").title()[:25], "apellido": "Humo", "correo": correo,
                                                "contrasena": TEMPORAL, "rolId": ROL[rol], "areaId": area["id"]}, admin)
        verifica(f"crear usuario {rol}", estado, 200)
        estado, tok, resp = iniciar_sesion(correo, TEMPORAL)
        verifica(f"{rol} entra con la temporal y debe cambiarla", (estado, resp.get("debeCambiarContrasena")), (200, True))
        estado, _ = llamar("GET", "Solicitudes", token=tok)
        verifica(f"{rol} con contraseña temporal solo puede cambiarla", estado, 403)
        estado, _ = llamar("PUT", "Cuenta/Contrasena", {"contrasenaActual": TEMPORAL, "contrasenaNueva": DEFINITIVA}, tok)
        verifica(f"{rol} cambia su contraseña", estado, 204)
        estado, _ = llamar("GET", "Solicitudes", token=tok)
        verifica(f"el token anterior al cambio de contraseña ya no sirve ({rol})", estado, 401)
        estado, tok, resp = iniciar_sesion(correo, DEFINITIVA)
        verifica(f"{rol} entra con la definitiva", (estado, resp.get("debeCambiarContrasena")), (200, False))
        usuarios[clave] = {"id": u["id"], "token": tok, "correo": correo}
    estado, _ = llamar("PUT", f"Areas/{area['id']}/Jefe", {"jefeId": usuarios["jefe_area"]["id"]}, admin)
    verifica("asignar el jefe del área", estado, 200)

    paso("Permisos: lo que cada rol NO puede hacer")
    verifica("el solicitante no lista usuarios", llamar("GET", "Usuarios", token=usuarios["solicitante"]["token"])[0], 403)
    verifica("el técnico no crea herramientas", llamar("POST", "Herramientas", {"nombre": "X"}, usuarios["tecnico"]["token"])[0], 403)
    verifica("finanzas no ve reportes", llamar("GET", "Reportes/Ordenes", token=usuarios["finanzas"]["token"])[0], 403)
    verifica("sin sesión no se entra", llamar("GET", "Ordenes")[0], 401)

    paso("Inventario")
    estado, cond = llamar("GET", "CatalogosAdmin/condiciones", token=admin)
    estado, herramienta = llamar("POST", "Herramientas", {"nombre": f"Taladro {sufijo}", "marca": "Humo", "cantidad": 2, "valorReposicion": 800,
                                                         "fechaAdquisicion": "2026-01-01T00:00:00", "condicionId": cond[0]["id"], "estadoId": activa["id"]}, admin)
    verifica("crear herramienta", estado, 200)
    estado, material = llamar("POST", "Materiales", {"codigo": f"H-{sufijo}", "nombre": "Cable humo", "unidadMedida": "Metro", "cantidadInicial": 50, "cantidadMinima": 5}, admin)
    verifica("crear material con existencia", (estado, material["cantidadDisponible"]), (200, 50))
    estado, material = llamar("POST", f"Materiales/{material['id']}/Entradas", {"cantidad": 10, "observaciones": "Compra"}, admin)
    verifica("entrada de material", (estado, material["cantidadDisponible"]), (200, 60))

    paso("Compra recibida")
    # Una herramienta sin número de serie se da de alta sin piezas: las trae la compra
    estado, martillo = llamar("POST", "Herramientas", {"nombre": f"Martillo {sufijo}", "marca": "Humo", "cantidad": 0, "valorReposicion": 150,
                                                      "fechaAdquisicion": "2026-01-01T00:00:00", "condicionId": cond[0]["id"], "estadoId": activa["id"]}, admin)
    verifica("alta de herramienta sin piezas", (estado, martillo.get("cantidad") if isinstance(martillo, dict) else None), (200, 0))
    compra = {"fechaRecepcion": time.strftime("%Y-%m-%d"), "proveedor": f"Proveedor {sufijo}", "numeroFactura": f"F-{sufijo}", "numeroOrdenCompra": "OC-HUMO",
              "partidas": [{"materialId": material["id"], "cantidad": 15, "costoUnitario": 9.5}, {"codHerramientas": martillo["id"], "cantidad": 4}]}
    verifica("el técnico no registra compras", llamar("POST", "Compras", compra, usuarios["tecnico"]["token"])[0], 403)
    estado, recibida = llamar("POST", "Compras", compra, usuarios["jefe_ejecutor"]["token"])
    verifica("el jefe ejecutor registra la compra", (estado, recibida.get("total") if isinstance(recibida, dict) else None), (200, 142.5))
    verifica("la compra sube la existencia del material", llamar("GET", f"Materiales/{material['id']}", token=admin)[1]["cantidadDisponible"], 75)
    verifica("la compra trae las piezas de la herramienta", llamar("GET", f"Herramientas/{martillo['id']}", token=admin)[1]["cantidad"], 4)
    verifica("la misma factura no se registra dos veces", llamar("POST", "Compras", compra, usuarios["jefe_ejecutor"]["token"])[0], 409)
    verifica("la compra sale en la lista", llamar("GET", f"Compras?texto=F-{sufijo}", token=admin)[1]["total"], 1)

    paso("Solicitud")
    s = usuarios["solicitante"]["token"]
    estado, sol = llamar("POST", "Solicitudes", {"edificioId": edificio["id"], "lugarFalla": "Aula 4", "descripcion": "No hay luz en el aula", "ejecucion": "Interno"}, s)
    verifica("crear solicitud", estado, 200)
    folio = sol["folio"]
    verifica("el jefe ejecutor no ve (ni acepta) una solicitud que sigue por aprobar", llamar("PUT", f"Solicitudes/{folio}/Aceptar", token=usuarios["jefe_ejecutor"]["token"])[0], 404)
    exito("aprueba el jefe de área", llamar("PUT", f"Solicitudes/{folio}/Aprobar", token=usuarios["jefe_area"]["token"]))
    exito("acepta el jefe ejecutor", llamar("PUT", f"Solicitudes/{folio}/Aceptar", token=usuarios["jefe_ejecutor"]["token"]))

    paso("Orden de trabajo")
    je, jo, tec = usuarios["jefe_ejecutor"]["token"], usuarios["jefe_oficina"]["token"], usuarios["tecnico"]["token"]
    estado, orden = llamar("POST", "Ordenes", {"folioSolicitud": folio, "tipoServicioId": tipo["id"], "trabajoARealizar": "Revisar la instalación del aula",
                                               "tipoGestion": "Correctivo", "ejecucion": "Interno"}, je)
    verifica("crear la orden sin técnico", estado, 200)
    n = orden["numControl"]
    exito("el jefe de oficina asigna al técnico", llamar("PUT", f"Ordenes/{n}/Tecnico", {"tecnicoId": usuarios["tecnico"]["id"]}, jo))
    exito("el técnico inicia el diagnóstico", llamar("PUT", f"Ordenes/{n}/Diagnostico", token=tec))
    estado, _ = llamar("POST", f"Ordenes/{n}/Dictamen", token=tec, multipart={
        "campos": {"descripcion": "Falla en el breaker", "requiereCompra": "true", "costoEstimado": "1500.00", "refacciones": "Breaker 20A", "diasEstimados": "3"},
        "archivos": {"fotos": ("falla.jpg", "image/jpeg", JPG)}})
    verifica("el técnico emite el dictamen con foto", estado, 200)

    paso("Autorización del gasto (Encargado, Subdirector, Finanzas)")
    exito("valida el Encargado", llamar("PUT", f"Ordenes/{n}/Autorizacion/Validar", token=je))
    exito("el visto bueno lo da el Subdirector", llamar("PUT", f"Ordenes/{n}/Autorizacion/VistoBueno", token=usuarios["subdir"]["token"]))
    exito("autoriza Finanzas con la cotización", llamar("POST", f"Ordenes/{n}/Autorizacion/Autorizar", token=usuarios["finanzas"]["token"], multipart={
        "campos": {"partida": "35101", "montoAutorizado": "1500.00"}, "archivos": {"cotizacion": ("cotizacion.pdf", "application/pdf", PDF)}}))
    estado, aut = llamar("GET", f"Ordenes/{n}/Autorizacion", token=je)
    verifica("la autorización quedó Autorizada", (estado, aut["autorizacion"]), (200, "Autorizada"))

    paso("Herramienta y trabajo")
    estado, prestamo = llamar("POST", "Prestamos", {"numControl": n, "codHerramientas": herramienta["id"], "cantidad": 1}, tec)
    verifica("el técnico pide la herramienta", (estado, prestamo["estado"]), (200, "Solicitada"))
    estado, prestamo = llamar("PUT", f"Prestamos/{prestamo['id']}/Entrega", token=je)
    verifica("el Encargado la entrega", (estado, prestamo["estado"]), (200, "Prestada"))
    exito("el técnico pausa", llamar("PUT", f"Ordenes/{n}/Pausa", {"motivo": "Falta una pieza"}, tec))
    exito("el técnico reanuda", llamar("PUT", f"Ordenes/{n}/Reanudar", token=tec))
    exito("el técnico finaliza con material", llamar("PUT", f"Ordenes/{n}/Finalizar", {"trabajoRealizado": "Se cambió el breaker", "materiales": [{"materialId": material["id"], "cantidad": 4}]}, tec))
    estado, mat = llamar("GET", f"Materiales/{material['id']}", token=admin)
    verifica("el material bajó", (estado, mat["cantidadDisponible"]), (200, 71))   # 50 iniciales + 10 de entrada + 15 de la compra - 4 usados
    verifica("no se cierra con la herramienta sin devolver", llamar("PUT", f"Ordenes/{n}/Cierre", {"contrasena": DEFINITIVA}, je)[0], 409)
    estado, _ = llamar("PUT", f"Prestamos/{prestamo['id']}/Devolucion", {"observaciones": "Sin novedades"}, je)
    verifica("el Encargado recibe la herramienta", estado, 200)

    paso("Cierre y consultas")
    verifica("cierra el jefe ejecutor con su contraseña", llamar("PUT", f"Ordenes/{n}/Cierre", {"contrasena": DEFINITIVA}, je)[0], 204)
    estado, pdf = llamar("GET", f"Ordenes/{n}/Pdf", token=je)
    verifica("el PDF de la orden", (estado, bytes(pdf[:5])), (200, b"%PDF-"))
    estado, rep = llamar("GET", "Reportes/Ordenes", token=je)
    verifica("reporte de órdenes", (estado, any(f[0] == str(n) for f in rep["filas"])), (200, True))
    estado, pdf = llamar("GET", "Reportes/Prestamos?formato=pdf", token=admin)
    verifica("reporte de préstamos en PDF", (estado, bytes(pdf[:5])), (200, b"%PDF-"))
    estado, rep = llamar("GET", "Reportes/Materiales", token=admin)
    verifica("reporte de consumo de materiales", (estado, "Cable humo (H-%s): 4 Metro" % sufijo in rep["totales"]), (200, True))
    estado, bit = llamar("GET", f"Bitacora?entidad=Orden&clave={n}", token=admin)
    acciones = [r["accion"] for r in bit["datos"]] if estado == 200 else []
    verifica("la bitácora de la orden tiene su historia", ("Orden cerrada" in acciones, "Trabajo finalizado" in acciones, "Herramienta prestada" in acciones), (True, True, True))
    estado, orden_vista = llamar("GET", f"Solicitudes/{folio}", token=s)
    verifica("el solicitante ve su solicitud con la orden cerrada", (estado, orden_vista["orden"]["estado"]), (200, "Cerrada"))

    paso("Recuperación de contraseña (sin correo configurado solo se comprueba que responde igual)")
    for correo in (usuarios["tecnico"]["correo"], "nadie@prueba.mx"):
        verifica(f"solicitud para {correo}", llamar("POST", "Recuperacion/Solicitud", {"correo": correo})[0], 204)
    verifica("un token inventado se rechaza", llamar("POST", "Recuperacion/Contrasena", {"token": "inventado", "contrasenaNueva": "Nueva12345"})[0], 400)

    paso("Limpieza: desactivar las cuentas de la prueba")
    llamar("PUT", f"Areas/{area['id']}/Jefe", {"jefeId": None}, admin)
    for clave, u in usuarios.items():
        estado, _ = llamar("PUT", f"Usuarios/{u['id']}/Desactivacion", {"motivo": "Prueba de humo"}, admin)
        verifica(f"desactivar a {clave}", estado, 200)

    print(f"\n{pasaron} comprobaciones correctas, {len(fallos)} fallas")
    for f in fallos:
        print("  FALLA:", f)
    return 0 if not fallos else 1


if __name__ == "__main__":
    sys.exit(main())
