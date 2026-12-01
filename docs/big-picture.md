The following block diagram shows how the pieces fit together 

```mermaid
					flowchart LR
    User([Operator]) --> CLI["Migration CLI"]

    CLI --> Migrate["migrate"]
    CLI --> Reconcile["reconcile"]
    CLI --> Export["export"]

    subgraph Migration["Migration / ETL"]
        DRI[("DRI triplestore")]
        SQLite[("DRI SQLite database")]
        Sparql["SPARQL extractor"]
        Sql["SQL extractor"]
        ETL["Ordered ETL stages<br/>Extract and transform records"]
        Ingest["Staging ingest<br/>Read existing data and load updates"]

        ETL --> Ingest
        DRI --> Sparql --> ETL
        SQLite --> Sql --> ETL
    end

    Migrate --> ETL
    Ingest --> Staging[("Staging graph database")]

    subgraph Reconciliation["Reconciliation"]
        Sources["Metadata CSV<br/>Closure CSV<br/>Discover API"]
        Compare["Map source data<br/>and compare records"]
        Sources --> Compare
    end

    Reconcile --> Compare
    Staging -->|"Read staging records"| Compare

    subgraph Exporting["Export"]
        Retrieve["Retrieve record IDs<br/>and records"]
        Serialize["Generate output files"]
        Files[("JSON and/or XML files")]
        Retrieve --> Serialize --> Files
    end

    Export --> Retrieve
    Staging -->|"Read IDs and records"| Retrieve

    CLI -.-> Telemetry["Logs, metrics, and traces"]
    Ingest -.-> Telemetry
```