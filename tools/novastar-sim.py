#!/usr/bin/env python3
"""A stand-in NovaStar processor for tests (12 Dec 2026).

Listens on TCP, checks each request frame (55 AA ... checksum = sum of bytes after the header + 0x5555), keeps the
registers it is written, answers reads from them and writes with an empty answer (AA 55, same serial). The model
register (0x00000002) answers the model id given with --model (VX1000 = 0C62). Every write is printed as
"WRITE <register hex> <data hex>" so a test can follow what Wall Pro sent.

  python3 tools/novastar-sim.py --port 15200 --model 0C62
"""
import argparse, socket, socketserver, struct, sys, threading

ap = argparse.ArgumentParser()
ap.add_argument('--port', type=int, default=15200)
ap.add_argument('--model', default='0C62')
ap.add_argument('--refuse', action='store_true', help='answer every write with an error code')
A = ap.parse_args()
regs = {0x00000002: bytes.fromhex(A.model), 0x02000001: bytes([0xFF])}
lock = threading.Lock()


def checksum(b):
    s = (sum(b[2:]) + 0x5555) & 0xFFFF
    return bytes([s & 0xFF, s >> 8])


class H(socketserver.BaseRequestHandler):
    def handle(self):
        buf = b''
        while True:
            try:
                d = self.request.recv(4096)
            except OSError:
                return
            if not d:
                return
            buf += d
            while len(buf) >= 20:
                i = buf.find(b'\x55\xaa')
                if i < 0:
                    buf = b''
                    break
                buf = buf[i:]
                if len(buf) < 18:
                    break
                write = buf[10] == 1
                ln = struct.unpack_from('<H', buf, 16)[0]
                total = 18 + (ln if write else 0) + 2
                if len(buf) < total:
                    break
                fr, buf = buf[:total], buf[total:]
                if checksum(fr[:-2]) != fr[-2:]:
                    print('BADSUM', fr.hex(), flush=True)
                    continue
                serial, dest, dev, port = fr[3], fr[5], fr[6], fr[7]
                addr = struct.unpack_from('<I', fr, 12)[0]
                if write:
                    data = fr[18:18 + ln]
                    with lock:
                        regs[addr] = data
                    print('RAW ' + fr.hex(), flush=True)
                    print('WRITE %08X %s' % (addr, data.hex()), flush=True)
                    out = bytes([0xAA, 0x55, 0x01 if A.refuse else 0x00, serial, dest, 0xFE, dev, port, fr[8], fr[9], 1, 0]) + fr[12:16] + b'\x00\x00'
                else:
                    with lock:
                        data = (regs.get(addr, b'') + b'\x00' * ln)[:ln]
                    print('READ %08X' % addr, flush=True)
                    out = bytes([0xAA, 0x55, 0, serial, dest, 0xFE, dev, port, fr[8], fr[9], 0, 0]) + fr[12:16] + struct.pack('<H', len(data)) + data
                self.request.sendall(out + checksum(out))


class S(socketserver.ThreadingTCPServer):
    allow_reuse_address = True
    daemon_threads = True


print('NovaStar simulator on port', A.port, 'model', A.model, flush=True)
S(('127.0.0.1', A.port), H).serve_forever()
