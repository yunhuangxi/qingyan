"""Prepare the embedded offline data. Reads only textual indicators and upstream notices."""
import hashlib, io, re, zipfile, urllib.request
from pathlib import Path
root = Path(__file__).resolve().parents[1]
cache = root / "artifacts" / "engines17"
cache.mkdir(exist_ok=True, parents=True)
feeds = [
    ("reversinglabs/reversinglabs-yara-rules", "e0a0be54aa1e11ccfd6854e4f19e9476f328fd84", "8572f9efc8f5b196e8343a9bb74a5da2c403665670a891f1b0ac7d3fa54eefd0"),
    ("bartblaze/Yara-rules", "f7ef33949d1dba0c35bbf52ca45aa9ce3ddb6f72", "9387a552fae112e441b96082ebca0de1c4e04f4777aa4fe84bfe08e493130359"),
    ("ESET/malware-ioc", "b32ec0c4fba9c45421d72749fe09ae8b703d318f", "13f03ae2efa5b86fd805adf206e0bc28b7f7331bb0573c4fa3a1f5ab4dbaea1b")
]
def fetch(url, name):
    path = cache / name
    if not path.exists():
        with urllib.request.urlopen(url, timeout=90) as f:
            path.write_bytes(f.read())
    return path.read_bytes()
yr = fetch("https://raw.githubusercontent.com/VirusTotal/yara-x/v1.25.0/LICENSE", "yara-x-license.txt").decode("utf8")
license_text = "VirusTotal/YARA-X v1.25.0\nhttps://github.com/VirusTotal/yara-x\n\n" + yr
rules, hashes, revisions = [], set(), []
for repo, commit, digest in feeds:
    data = fetch("https://codeload.github.com/"+repo+"/zip/"+commit, repo.split('/')[0]+".zip")
    if hashlib.sha256(data).hexdigest() != digest:
        raise ValueError("Archive changed: " + repo)
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        revisions.append(commit)
        for key in z.namelist():
            name = key.split("/", 1)[1]
            if name == "LICENSE":
                license_text += "\n\nhttps://github.com/"+repo+"/tree/"+commit+"\n\n"+z.read(key).decode("utf8")
            if repo.startswith("ESET/"):
                if name.endswith("/samples.sha256"):
                    hashes.update(re.findall(r"(?i)\b[a-f0-9]{64}\b",z.read(key).decode("utf8").lower()))
            elif name.endswith((".yar", ".yara")) and name.startswith(("rules/","yara/")) and "/hacktools/" not in name and "/generic/" not in name:
                rules.append(z.read(key).decode("utf-8-sig"))
if len(hashes) != 6162 or len(rules) != 378:
    raise ValueError("Unexpected source set")
with zipfile.ZipFile(root / "resources" / "offline.qdb","w") as z:
    for key, text in [("rules.yar","\n\n".join(rules)),("sha256.txt","\n".join(sorted(hashes))),("sources.txt","\n".join(revisions))]:
        z.writestr(zipfile.ZipInfo(key), text.encode("utf8"),compress_type=zipfile.ZIP_DEFLATED,compresslevel=9)
(root / "resources" / "Engine-Notices.txt").write_bytes(license_text.encode("utf8"))
print(len(rules),"YARA files,",len(hashes),"ESET indicators")
