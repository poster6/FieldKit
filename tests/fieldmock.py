# FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
import http.server,json
class Demo(http.server.BaseHTTPRequestHandler):
 def do_POST(self):
  assert self.path=='/v1/chat/completions'
  assert self.headers['Authorization']=='Bearer sample-key'
  data=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
  assert data['model']=='mock' and 'sample-key' not in str(data)
  body=json.dumps({'choices':[{'message':{'content':json.dumps([dict(id=0,intro='test',note='OK',status='unknown',quote='Support MSK 0.5.1',url='https://not-a-real-host.invalid')])}}]}).encode()
  self.send_response(200); self.send_header('Content-Length',str(len(body))); self.end_headers(); self.wfile.write(body)
if __name__ == "__main__":
 with http.server.HTTPServer(('127.0.0.1',18496),Demo) as s:
  s.timeout=15
  s.handle_request()
