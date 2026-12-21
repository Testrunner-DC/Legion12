"""Local director voice. Run via Start-L12Commentary.ps1, never on a public interface."""
import argparse
import hmac
import json
import queue
import secrets
import subprocess
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

import numpy as np
import torch
from faster_qwen3_tts import FasterQwen3TTS


class Selector:
    """Optional local editor. An untrusted completion can only select an existing sentence."""
    def __init__(self):
        self.jobs = queue.Queue(1)
        self.ready = False
        self.process = None
        threading.Thread(target=self.run, daemon=True).start()

    def run(self):
        try:
            self.process = subprocess.Popen(
                ['node', str(Path(__file__).with_name('select.mjs'))],
                stdin=subprocess.PIPE, stdout=subprocess.PIPE, encoding='utf-8')
            proc = self.process
            for line in proc.stdout:
                if line.strip() == 'READY':
                    self.ready = True
                    break
            while self.ready:
                options, answer = self.jobs.get()
                proc.stdin.write(json.dumps(options) + '\n')
                proc.stdin.flush()
                result = proc.stdout.readline()
                if not result:
                    break
                answer.put(1 if result.strip() == 'B' else 0)
        except (OSError, ValueError):
            pass
        finally:
            self.ready = False

    def choose(self, options):
        if self.ready and len(options) == 2:
            answer = queue.Queue(1)
            try:
                self.jobs.put_nowait((options, answer))
                return answer.get(timeout=1.8)
            except (queue.Full, queue.Empty):
                pass
        return 0


def chunks(model, text):
    torch.manual_seed(2601)
    for audio, rate, _ in model.generate_custom_voice_streaming(
            text=text, speaker='Serena', language='Chinese', chunk_size=5,
            max_new_tokens=min(320, len(text) * 7 + 32), temperature=.75, top_p=.94):
        if rate != 24000:
            raise ValueError('Unexpected sample rate')
        if len(audio):
            yield np.clip(audio * 34500, -32766, 32766).astype('<i2').tobytes()


class Voice(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass  # No request, token or spoken text logs.

    def allowed(self):
        return (self.headers.get('Host') == '127.0.0.1:18762'
                and self.headers.get('Origin') == self.server.origin
                and self.path in ('/ready', '/speak'))

    def reply(self, status, choice=0):
        self.send_response(status)
        self.send_header('Access-Control-Allow-Origin', self.server.origin)
        self.send_header('Access-Control-Allow-Headers', 'Content-Type, X-L12-Code')
        self.send_header('Access-Control-Allow-Methods', 'POST')
        self.send_header('Access-Control-Allow-Private-Network', 'true')
        self.send_header('Access-Control-Expose-Headers', 'X-Choice, X-Editor')
        self.send_header('X-Choice', str(choice))
        self.send_header('X-Editor', 'local' if self.server.editor.ready else 'rules')
        self.send_header('Content-Type', 'application/octet-stream')
        self.send_header('Cache-Control', 'no-store')
        self.end_headers()

    def do_OPTIONS(self):
        if self.allowed():
            self.reply(204)
        else:
            self.send_error(403)

    def do_POST(self):
        if not self.allowed():
            return self.send_error(403)
        if not hmac.compare_digest(self.headers.get('X-L12-Code', '').encode(), self.server.code):
            return self.reply(403)
        if self.path == '/ready':
            return self.reply(204)
        self.connection.settimeout(4)
        try:
            size = int(self.headers.get('Content-Length', 0))
            if not 0 < size <= 1536 or self.headers.get_content_type() != 'application/json':
                raise ValueError
            options = json.loads(self.rfile.read(size))
            if not isinstance(options, list) or not 1 <= len(options) <= 2:
                raise ValueError
            if not all(isinstance(s, str) and s.isprintable() and 0 < len(s.strip()) <= 64 for s in options):
                raise ValueError
        except (ValueError, OSError, RecursionError):
            return self.reply(400)
        index = self.server.editor.choose(options)
        if not self.server.gate.acquire(timeout=.45):
            return self.reply(429)
        try:
            self.reply(200, index)
            for data in chunks(self.server.model, options[index]):
                self.wfile.write(data)
        except (BrokenPipeError, ConnectionError, TimeoutError):
            pass
        except Exception as exc:
            print('语音合成失败', type(exc).__name__, flush=True)
        finally:
            self.server.gate.release()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--origin', default='https://legion-12.com')
    args = parser.parse_args()
    origin = urlsplit(args.origin)
    if (not origin.hostname or origin.username or origin.password or origin.path or origin.query
            or origin.fragment or not args.origin.isascii() or not args.origin.isprintable()
            or not (origin.scheme == 'https' or (origin.scheme == 'http' and origin.hostname in ('localhost', '127.0.0.1')))):
        parser.error('Expected one HTTPS origin or an HTTP loopback origin')
    with ThreadingHTTPServer(('127.0.0.1', 18762), Voice) as server:
        server.origin = args.origin
        server.gate = threading.Lock()
        server.code = secrets.token_hex(6).encode()
        server.editor = Selector()
        try:
            server.model = FasterQwen3TTS.from_pretrained(
                'tts', device='cuda', dtype=torch.bfloat16, attn_implementation='sdpa',
                max_seq_len=512, local_files_only=True)
            for _ in chunks(server.model, '欢迎收看十二军团。'):
                pass
            print('导播解说就绪', server.origin, '配对码', server.code.decode(), flush=True)
            server.serve_forever()
        except KeyboardInterrupt:
            pass
        finally:
            if server.editor.process:
                server.editor.process.terminate()


if __name__ == '__main__':
    main()
