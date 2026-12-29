"""Test .NET HTTP endpoints in offline mode and with a simulated local model."""
import http.server, json, os, pathlib, socket, subprocess, threading, time, urllib.request, urllib.error

root = pathlib.Path(__file__).resolve().parents[1]
dll = root/"src/TicketPilot/bin/Release/net10.0/TicketPilot.dll"
key = "local-ticketpilot-test-key-only"
class Handler(http.server.BaseHTTPRequestHandler):
    seen = []
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        Handler.seen.append(body)
        response = json.dumps({"message":{"content":json.dumps(
            {"category":"Access","priority":"P2","reason":"The login workflow is blocked."})}}).encode()
        self.send_response(200)
        self.send_header("Content-Type","application/json")
        self.send_header("Content-Length",str(len(response)))
        self.end_headers()
        self.wfile.write(response)
    def log_message(self,*args): pass

def run(use_model, model_port):
    with socket.socket() as s:
        s.bind(("127.0.0.1",0))
        port=s.getsockname()[1]
    base=f"http://127.0.0.1:{port}"
    env=os.environ.copy()
    env.update({"ASPNETCORE_URLS":base, "Triage__ApiKey":key,
                "Triage__UseOllama":str(use_model).lower(), "Triage__Model":"test-model",
                "Triage__OllamaUrl":f"http://127.0.0.1:{model_port}/api/chat"})
    p=subprocess.Popen(["dotnet",str(dll)],env=env,cwd=root/"src/TicketPilot",stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    def post(payload, auth=True):
        headers={"Content-Type":"application/json"}
        if auth: headers["X-Api-Key"]=key
        req=urllib.request.Request(base+"/api/triage",data=json.dumps(payload).encode(),headers=headers)
        try:
            with urllib.request.urlopen(req,timeout=4) as r: return r.status,json.loads(r.read())
        except urllib.error.HTTPError as e: return e.code,None
    try:
        for _ in range(80):
            try:
                if urllib.request.urlopen(base+"/health",timeout=1).status==200: break
            except (OSError,urllib.error.URLError): pass
            time.sleep(.1)
        else: raise RuntimeError("TicketPilot did not start")
        assert b"Ticket triage workspace" in urllib.request.urlopen(base+"/",timeout=3).read()
        assert b"/api/triage" in urllib.request.urlopen(base+"/dashboard.js",timeout=3).read()
        print("PASS: dashboard HTML and JavaScript served by the API")
        payload={"subject":"Sign in failed","description":"User test@example.com cannot sign in. password=example-secret"}
        assert post(payload,False)[0]==401
        assert post({"subject":"","description":"test"})[0]==400
        code,result=post(payload)
        assert code==200 and result["provider"]==("ollama" if use_model else "rules")
        assert result["category"]=="Access" and result["redactions"]==2 and result["humanReviewRequired"]
        print("PASS: HTTP auth, input validation and",result["provider"],"mode")
    finally:
        p.terminate()
        try: p.wait(timeout=8)
        except subprocess.TimeoutExpired: p.kill(); p.wait()
with http.server.ThreadingHTTPServer(("127.0.0.1",0),Handler) as model:
    threading.Thread(target=model.serve_forever,daemon=True).start()
    run(False,model.server_port)
    assert not Handler.seen
    run(True,model.server_port)
    model.shutdown()
    assert len(Handler.seen)==1
    data=json.dumps(Handler.seen[0])
    assert "REDACTED_EMAIL" in data and "REDACTED_SECRET" in data
    assert "test@example.com" not in data and "example-secret" not in data
    print("PASS: offline mode no model calls; simulated local adapter receives redacted text only")
