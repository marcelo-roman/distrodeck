run() { timeout 10 "$2" stats --no-stream --format "$1	{{.Name}}	{{.MemUsage}}	{{.CPUPerc}}" 2>/dev/null </dev/null; }
each_engine
true
