"""Launch Tuanjie headless with a case-deduplicated environment.

The harness can hand us both `NO_PROXY` and `no_proxy`; Tuanjie's Bee compiler
throws "Item has already been added. Key in dictionary: 'NO_PROXY'" on such a
duplicate environment block. Python's os.environ folds the duplicate keys and
we also drop proxy variables for this child only.

Usage: python Tools/run_tuanjie.py <projectDir> <executeMethod|-> <logFile>
"""
import os
import subprocess
import sys

TUANJIE = r"C:\Program Files\Tuanjie\Hub\Editor\2022.3.62t3\Editor\Tuanjie.exe"


def clean_env():
    env = {}
    for k, v in os.environ.items():
        env[k.upper()] = v
    for k in list(env):
        if k.endswith("_PROXY") or k == "NODE_USE_ENV_PROXY":
            env.pop(k, None)
    return env


def main():
    project, method, logfile = sys.argv[1:4]
    args = [TUANJIE, "-batchmode", "-nographics", "-quit", "-projectPath", project,
            "-executeMethod", method, "-logFile", logfile]
    proc = subprocess.run(args, env=clean_env())
    print("TUANJIE_EXIT", proc.returncode)
    sys.exit(proc.returncode)


if __name__ == "__main__":
    main()
