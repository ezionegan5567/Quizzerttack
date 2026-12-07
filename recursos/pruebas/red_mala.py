#!/usr/bin/env python3
"""
LAB 15 - Paso 6: Proxy local simulador de red mala (latencia + pérdida de paquetes).
Uso:
  python recursos/pruebas/red_mala.py --latencia 2000 --perdida 0.3
Luego en otra terminal PowerShell:
  $env:HTTPS_PROXY='http://127.0.0.1:8899'
  $env:HTTP_PROXY='http://127.0.0.1:8899'
  $env:NO_PROXY='127.0.0.1,localhost'
"""

import argparse
import random
import select
import socket
import threading
import time


def parse_connect_target(header_text: str):
    first_line = header_text.split("\r\n", 1)[0]
    parts = first_line.split()
    if len(parts) < 2:
        return None, None, None
    method, target = parts[0].upper(), parts[1]
    if method == "CONNECT":
        if ":" in target:
            host, port_s = target.rsplit(":", 1)
            return method, host, int(port_s)
        return method, target, 443
    # HTTP absoluto (http://host:port/path)
    if target.startswith("http://"):
        rest = target[7:]
        host_port = rest.split("/", 1)[0]
        if ":" in host_port:
            host, port_s = host_port.rsplit(":", 1)
            return method, host, int(port_s)
        return method, host_port, 80
    return method, None, None


def pipe_sockets(client_sock: socket.socket, remote_sock: socket.socket, inicio: float, perdida: float):
    sockets = [client_sock, remote_sock]
    try:
        while True:
            readable, _, exceptional = select.select(sockets, [], sockets, 30.0)
            if exceptional:
                break
            if not readable:
                continue
            for sock in readable:
                other = remote_sock if sock is client_sock else client_sock
                data = sock.recv(16384)
                if not data:
                    return
                # Los cortes simulados ocurren en los primeros 6 s de una conexión nueva.
                if (time.monotonic() - inicio) < 6.0 and random.random() < (perdida * 0.25):
                    return
                other.sendall(data)
    except OSError:
        pass
    finally:
        for s in (client_sock, remote_sock):
            try:
                s.close()
            except OSError:
                pass


def handle_client(client_sock: socket.socket, addr, latencia_ms: int, perdida: float):
    inicio = time.monotonic()
    remote_sock = None
    try:
        client_sock.settimeout(15.0)
        buf = b""
        while b"\r\n\r\n" not in buf and len(buf) < 65536:
            chunk = client_sock.recv(4096)
            if not chunk:
                client_sock.close()
                return
            buf += chunk

        header_end = buf.find(b"\r\n\r\n")
        header_bytes = buf[:header_end]
        rest = buf[header_end + 4 :]
        header_text = header_bytes.decode("latin-1", errors="replace")
        method, host, port = parse_connect_target(header_text)
        if not host:
            client_sock.sendall(b"HTTP/1.1 400 Bad Request\r\n\r\n")
            client_sock.close()
            return

        if latencia_ms > 0:
            time.sleep(latencia_ms / 1000.0)

        # Pérdida inicial de paquetes/conexiones en conexiones nuevas.
        if random.random() < perdida:
            print(f"[red_mala] CORTE simulado -> {host}:{port} (conexion nueva)")
            client_sock.close()
            return

        remote_sock = socket.create_connection((host, port), timeout=15.0)
        remote_sock.settimeout(None)
        client_sock.settimeout(None)

        if method == "CONNECT":
            client_sock.sendall(b"HTTP/1.1 200 Connection Established\r\n\r\n")
            if rest:
                remote_sock.sendall(rest)
        else:
            remote_sock.sendall(buf)

        print(f"[red_mala] OK {method} {host}:{port} (latencia={latencia_ms}ms)")
        pipe_sockets(client_sock, remote_sock, inicio, perdida)
    except Exception as exc:
        print(f"[red_mala] Error en conexion {addr}: {exc}")
        for s in (client_sock, remote_sock):
            if s is not None:
                try:
                    s.close()
                except OSError:
                    pass


def main():
    parser = argparse.ArgumentParser(description="Proxy local de red mala para Lab 15")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8899)
    parser.add_argument("--latencia", type=int, default=2000, help="Latencia en milisegundos")
    parser.add_argument("--perdida", type=float, default=0.3, help="Probabilidad de corte [0.0..1.0]")
    args = parser.parse_args()

    perdida = max(0.0, min(1.0, args.perdida))
    srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind((args.host, args.port))
    srv.listen(128)
    print(f"[red_mala] Escuchando en http://{args.host}:{args.port} | latencia={args.latencia} ms | perdida={perdida:.0%}")
    print("[red_mala] Ctrl+C para detener.")

    try:
        while True:
            client_sock, addr = srv.accept()
            t = threading.Thread(
                target=handle_client,
                args=(client_sock, addr, args.latencia, perdida),
                daemon=True,
            )
            t.start()
    except KeyboardInterrupt:
        print("\n[red_mala] Detenido.")
    finally:
        srv.close()


if __name__ == "__main__":
    main()
